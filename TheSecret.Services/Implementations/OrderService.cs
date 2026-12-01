using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Orders;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class OrderService : IOrderService
{
    private readonly ApplicationDbContext db;
    private readonly ICouponService coupons;
    private readonly IDeliveryOptionsService deliveryOptions;
    private readonly IBranchDeliveryPricingService pricingService;

    public OrderService(
        ApplicationDbContext db,
        ICouponService coupons,
        IDeliveryOptionsService deliveryOptions,
        IBranchDeliveryPricingService pricingService)
    {
        this.db = db;
        this.coupons = coupons;
        this.deliveryOptions = deliveryOptions;
        this.pricingService = pricingService;
    }

    public OrderService(
        ApplicationDbContext db,
        ICouponService coupons,
        IDeliveryOptionsService deliveryOptions)
        : this(
            db,
            coupons,
            deliveryOptions,
            new BranchDeliveryPricingService(
                db,
                TimeProvider.System,
                new DeliveryRoutingService(db, Options.Create(new DeliveryRoutingSettings())),
                deliveryOptions,
                Options.Create(new DeliverySchedulingSettings())))
    {
    }

    public async Task<Order> CreateAsync(int userId, CreateOrderRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await CommerceLocks.UserAsync(db, userId);
        var deliveryAddress = await db.Set<Address>().SingleOrDefaultAsync(address => address.Id == request.AddressId && address.UserId == userId);
        if (deliveryAddress is null)
            throw ApiException.Missing("Address not found.");
        if (request.RequestedDeliveryAt.HasValue && request.RequestedDeliveryAt.Value.ToUniversalTime() <= DateTime.UtcNow)
            throw ApiException.Invalid("Requested delivery time must be in the future.");
        var settings = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(setting => setting.Id == 1);
        if (settings is { IsStoreOpen: false } || settings is { IsDeliveryEnabled: false })
            throw ApiException.Conflict("The store is not accepting delivery orders.");
        var cart = await db.Carts.Include(cart => cart.Items).SingleOrDefaultAsync(cart => cart.UserId == userId);
        if (cart is null || cart.Items.Count == 0) throw ApiException.Invalid("Cart is empty.");

        var order = new Order
        {
            UserId = userId, AddressId = request.AddressId, CustomerNote = request.CustomerNote?.Trim(),
            RequestedDeliveryAt = request.RequestedDeliveryAt?.ToUniversalTime()
        };
        var branch = await BranchInventory.SelectBranchAsync(db, request.BranchId, pickup: false);
        BranchInventory.Snapshot(order, branch, pickup: false);
        var priceTime = DateTime.UtcNow;
        var deliveryProducts = new List<Product>();
        var preparationHours = 0;
        foreach (var item in cart.Items.OrderBy(item => item.ProductId))
        {
            var product = await CommerceLocks.ProductAsync(db, item.ProductId);
            if (product.SellerVendorId.HasValue && !await db.Vendors.AnyAsync(v => v.Id == product.SellerVendorId && v.IsActive))
                throw ApiException.Conflict("The seller for a cart product is unavailable.");
            deliveryProducts.Add(product);
            var variantSelection = await VariantCommerce.ResolveAsync(db, product, item.ProductVariantId, item.Quantity);
            var unitPrice = variantSelection.Price;
            if (!product.IsActive || product.Price <= 0 || item.Quantity is < 1 or > 100)
                throw ApiException.Conflict("A cart product is unavailable or has insufficient stock.");
            var assignment = await BranchInventory.ReserveAsync(db, product, branch, false, item.Quantity);
            preparationHours = Math.Max(preparationHours, assignment?.PreparationHours ?? 0);
            if (variantSelection.Variant is not null) variantSelection.Variant.StockQuantity -= item.Quantity;
            order.Items.Add(new OrderItem { SellerVendorId = product.SellerVendorId, ProductId = product.Id, ProductVariantId = item.ProductVariantId, CustomizationDetails = variantSelection.Label, BranchProductId = assignment?.Id, ProductName = product.Name + (variantSelection.Label is null ? "" : " — " + variantSelection.Label),
                Quantity = item.Quantity, UnitPrice = unitPrice, LineTotal = unitPrice * item.Quantity });
        }
        order.DeliveryOption = request.DeliveryOption ?? (request.RequestedDeliveryAt.HasValue ? "Scheduled" : "Standard");
        order.RequestedDeliveryAt = await deliveryOptions.ValidateAsync(deliveryProducts, request.DeliveryOption, request.RequestedDeliveryAt, preparationHours);
        order.RequestedDeliveryAt = await pricingService.ResolveCheckoutTimeAsync(branch, deliveryProducts, order.DeliveryOption,
            order.RequestedDeliveryAt, request.RequestedDeliveryAt.HasValue || order.DeliveryOption is "Scheduled" or "Surprise");
        var (fee, verifiedDistance, ruleId) = await pricingService.CalculateCheckoutDeliveryFeeAsync(
            branch, order.DeliveryOption, order.RequestedDeliveryAt, deliveryAddress, deliveryProducts);
        order.DeliveryFee = fee;
        order.DeliveryDistanceKm = verifiedDistance;
        order.DeliveryRuleId = ruleId;
        order.Subtotal = order.Items.Sum(item => item.LineTotal);
        Coupon? coupon = null;
        if (!string.IsNullOrWhiteSpace(request.CouponCode))
        {
            var code = request.CouponCode.Trim().ToUpperInvariant();
            coupon = await db.Coupons.FromSqlInterpolated($"SELECT * FROM [Coupons] WITH (UPDLOCK, HOLDLOCK) WHERE [Code] = {code}").SingleOrDefaultAsync();
            var validation = await coupons.ValidateAsync(userId, code);
            if (validation.IsValid && validation.Subtotal != order.Subtotal)
                throw ApiException.Conflict("Product prices changed. Refresh your cart and try again.");
            if (coupon is null || !validation.IsValid) throw ApiException.Invalid(validation.Message);
            order.CouponCode = coupon.Code;
            order.DiscountAmount = validation.DiscountAmount;
            coupon.UsedCount++;
        }
        order.TotalAmount = order.Subtotal - order.DiscountAmount + order.DeliveryFee;
        db.Orders.Add(order);
        db.CartItems.RemoveRange(cart.Items);
        cart.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        if (coupon is not null)
            db.CouponRedemptions.Add(new CouponRedemption { CouponId = coupon.Id, UserId = userId,
                OrderId = order.Id, DiscountAmount = order.DiscountAmount });
        AddNotification(order, "Order placed", "Your order has been placed.");
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return order;
    }

    public async Task<IReadOnlyList<Order>> GetMyOrdersAsync(int userId)
    {
        var orders = await db.Orders.AsNoTracking().Include(order => order.Items)
            .Where(order => order.UserId == userId).OrderByDescending(order => order.Id).ToListAsync();
        await LoadPaymentSummariesAsync(orders);
        return orders;
    }

    public async Task<Order?> GetByIdAsync(int orderId, int userId)
    {
        var order = await db.Orders.AsNoTracking().Include(order => order.Items)
            .SingleOrDefaultAsync(order => order.Id == orderId && order.UserId == userId);
        if (order is not null) await LoadPaymentSummariesAsync([order]);
        return order;
    }

    private async Task LoadPaymentSummariesAsync(IReadOnlyCollection<Order> orders)
    {
        if (orders.Count == 0) return;
        var ids = orders.Select(o => o.Id).ToArray();
        var summaries = await (from p in db.Payments.AsNoTracking()
            join c in db.BankTransferClaims.AsNoTracking() on p.Id equals c.PaymentId into claims
            from c in claims.DefaultIfEmpty()
            where ids.Contains(p.OrderId)
            orderby p.Status == "Paid" descending, p.Id descending
            select new { p.OrderId, Summary = new CustomerPaymentSummary(p.Id, p.Method, p.Status,
                c == null ? null : c.Status, c == null ? null : c.ProofFileName) }).ToListAsync();
        var latest = summaries.GroupBy(p => p.OrderId).ToDictionary(group => group.Key, group => group.First().Summary);
        foreach (var order in orders) order.PaymentSummary = latest.GetValueOrDefault(order.Id);
    }

    public async Task<IReadOnlyList<Order>> GetAllAsync() => await db.Orders.AsNoTracking().Include(order => order.Items)
        .OrderByDescending(order => order.Id).ToListAsync();

    public async Task<bool> UpdateStatusAsync(int orderId, string status)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await db.Orders.AnyAsync(order => order.Id == orderId)) return false;
        var order = await CommerceLocks.OrderAsync(db, orderId);
        if (order.Status == status) {
            await EnsureReadyDelivery(order);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return true;
        }
        if (status == "Cancelled") await Cancel(db, order, customer: false);
        else if (order.Fulfillment == "Pickup" && order.Status == "Ready" && status == "Delivered")
        {
            await OrderPaymentCompletion.VerifyAsync(db, order, DateTime.UtcNow);
            await BranchInventory.ReleaseAsync(db, order, completed: true);
            order.Status = "Delivered";
            AddNotification(order, "Order collected", "Your pickup order has been collected.");
        }
        else
        {
            var next = order.Status switch { "Pending" => "Confirmed", "Confirmed" => "Preparing", "Preparing" => "Ready", _ => "" };
            if (status != next || next.Length == 0)
                throw ApiException.Conflict("Invalid order status transition. Dispatch and delivery are updated through the delivery API.");
            order.Status = status;
            await EnsureReadyDelivery(order);
            AddNotification(order, "Order updated", $"Your order is now {status}.");
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task<bool> CancelAsync(int orderId, int userId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await db.Orders.AnyAsync(order => order.Id == orderId && order.UserId == userId)) return false;
        var order = await CommerceLocks.OrderAsync(db, orderId);
        if (order.UserId != userId) return false;
        if (order.Status == "Cancelled") return true;
        await Cancel(db, order, customer: true);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    private async Task EnsureReadyDelivery(Order order)
    {
        if (order.Status == "Ready" && order.Fulfillment != "Pickup"
            && !await db.Deliveries.AnyAsync(d => d.OrderId == order.Id))
            db.Deliveries.Add(new Delivery { OrderId = order.Id, DeliveryMethod = "Own",
                DeliveryFee = order.DeliveryFee, ScheduledAt = order.RequestedDeliveryAt });
    }

    internal static async Task Cancel(ApplicationDbContext db, Order order, bool customer)
    {
        if (order.Status is "Delivered" or "OutForDelivery"
            || (customer && order.Status is not ("Pending" or "Confirmed")))
            throw ApiException.Conflict("This order can no longer be cancelled.");
        if (await db.Payments.AnyAsync(payment => payment.OrderId == order.Id && payment.Status == "Paid"))
            throw ApiException.Conflict("A paid order requires a refund before cancellation; refunds are not configured.");
        var delivery = await db.Deliveries.SingleOrDefaultAsync(delivery => delivery.OrderId == order.Id);
        if (delivery?.Status is "PickedUp" or "OutForDelivery" or "Delivered")
            throw ApiException.Conflict("The order has already been picked up.");
        await BranchInventory.ReleaseAsync(db, order, completed: false);
        var redemption = await db.CouponRedemptions.SingleOrDefaultAsync(redemption => redemption.OrderId == order.Id);
        if (redemption is not null)
        {
            var coupon = await db.Coupons.FromSqlInterpolated($"SELECT * FROM [Coupons] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {redemption.CouponId}").SingleAsync();
            coupon.UsedCount = Math.Max(0, coupon.UsedCount - 1);
            db.CouponRedemptions.Remove(redemption);
        }
        foreach (var payment in await db.Payments.Where(payment => payment.OrderId == order.Id && payment.Status == "Pending").ToListAsync())
            payment.Status = "Cancelled";
        if (delivery is not null) delivery.Status = "Cancelled";
        order.Status = "Cancelled";
        order.PaymentStatus = "Cancelled";
        db.Notifications.Add(new Notification { UserId = order.UserId, OrderId = order.Id,
            Title = "Order cancelled", Message = "Your order has been cancelled.", Type = "Order" });
    }

    private void AddNotification(Order order, string title, string message) => db.Notifications.Add(new Notification
    { UserId = order.UserId, OrderId = order.Id, Title = title, Message = message, Type = "Order" });
}
