using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Checkout;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;

namespace TheSecret.API.Controllers;

[ApiController, Route("api/checkout")]
public sealed class CheckoutController : ControllerBase
{
    private readonly ApplicationDbContext db;
    private readonly AuthSession session;
    private readonly IDeliveryOptionsService deliveryOptions;
    private readonly IBranchDeliveryPricingService pricingService;

    [Microsoft.Extensions.DependencyInjection.ActivatorUtilitiesConstructor]
    public CheckoutController(
        ApplicationDbContext db,
        AuthSession session,
        IDeliveryOptionsService deliveryOptions,
        IBranchDeliveryPricingService pricingService)
    {
        this.db = db;
        this.session = session;
        this.deliveryOptions = deliveryOptions;
        this.pricingService = pricingService;
    }

    public CheckoutController(
        ApplicationDbContext db,
        AuthSession session,
        IDeliveryOptionsService deliveryOptions)
        : this(
            db,
            session,
            deliveryOptions,
            new BranchDeliveryPricingService(
                db,
                TimeProvider.System,
                new DeliveryRoutingService(db, Microsoft.Extensions.Options.Options.Create(new DeliveryRoutingSettings())),
                deliveryOptions,
                Microsoft.Extensions.Options.Options.Create(new DeliverySchedulingSettings())))
    {
    }

    [HttpGet("options")]
    public async Task<IActionResult> Options([FromServices] IOptions<CodSettings>? codOptions = null)
    {
        var settings = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1);
        var cod = settings?.PaymentConfigurationJson is string paymentJson
            ? System.Text.Json.JsonSerializer.Deserialize<TheSecret.Models.DTOs.Payments.PaymentConfiguration>(paymentJson)?.CashOnDelivery
            : null;
        cod ??= codOptions?.Value ?? new CodSettings();
        var pickup = settings is { IsPickupEnabled: true } && !string.IsNullOrWhiteSpace(settings.Address);
        return Ok(new
        {
            StoreName = settings?.StoreName ?? "The Secret Gift",
            City = settings?.City ?? "Kurunegala",
            IsStoreOpen = settings?.IsStoreOpen ?? false,
            IsDeliveryEnabled = settings?.IsDeliveryEnabled ?? false,
            IsPickupEnabled = settings?.IsPickupEnabled ?? false,
            BaseDeliveryFee = settings?.BaseDeliveryFee,
            Branches = await db.Branches.AsNoTracking().Where(b => b.IsActive && (b.AllowPickup || b.AllowDelivery)).OrderBy(b => b.Name).ToListAsync(),
            Currency = settings?.Currency ?? "LKR",
            CodFee = cod.Enabled ? cod.Surcharge : 0,
            CodEnabled = cod.Enabled,
            PickupLocations = pickup ? new[] { new {
                Id = "store-1", Name = settings!.StoreName, settings.Address, settings.City,
                OpeningTime = settings.OpeningTime.ToString("HH:mm"),
                ClosingTime = settings.ClosingTime.ToString("HH:mm"), settings.ContactPhone
            } } : [],
        });
    }

    [Authorize, HttpGet("fulfilment-options"), HttpGet("fulfillment-options")]
    public async Task<IActionResult> FulfilmentOptions(
        [FromQuery] int? productId,
        [FromQuery] DateOnly? date,
        [FromQuery] int? addressId,
        [FromQuery] string? district,
        [FromQuery] string? city,
        [FromQuery] string? address,
        [FromQuery] decimal? latitude,
        [FromQuery] decimal? longitude,
        [FromQuery] int? branchId,
        [FromQuery] int[]? cartItemIds = null,
        [FromQuery] int quantity = 1)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await pricingService.GetFulfilmentOptionsAsync(
            userId, productId, date, addressId, district, city, address, latitude, longitude, branchId, cartItemIds, quantity);
        return Ok(result);
    }

    [Authorize, HttpPost("orders")]
    public async Task<IActionResult> PlaceOrder(CheckoutRequest request)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (request.RequestId == Guid.Empty) throw ApiException.Invalid("A checkout reference is required.");
        if (string.IsNullOrWhiteSpace(request.RecipientName) || string.IsNullOrWhiteSpace(request.PhoneNumber))
            throw ApiException.Invalid("Recipient name and phone number are required.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        await CommerceLocks.UserAsync(db, userId);
        // A retry after a lost response must not reserve stock or create a second order.
        var reference = $"Checkout reference: {request.RequestId:D}";
        var existing = await db.Orders.AsNoTracking().Include(o => o.Items)
            .SingleOrDefaultAsync(o => o.UserId == userId && o.CustomerNote != null && o.CustomerNote.StartsWith(reference));
        if (existing is not null) return Ok(existing);

        var settings = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1);
        if (settings is null || !settings.IsStoreOpen) throw ApiException.Conflict("The store is not accepting orders right now.");
        var pickup = request.Fulfillment == "Pickup";
        var branch = await BranchInventory.SelectBranchAsync(db, request.BranchId, pickup);
        if (!pickup && !settings.IsDeliveryEnabled) throw ApiException.Conflict("Delivery is currently unavailable.");
        if (request.RequestedDeliveryAt.HasValue && request.RequestedDeliveryAt.Value.ToUniversalTime() <= DateTime.UtcNow)
            throw ApiException.Invalid("Choose a future delivery or pickup time.");

        Address address;
        if (pickup)
        {
            if (!settings.IsPickupEnabled || (branch is null && (request.PickupLocationId != "store-1" || string.IsNullOrWhiteSpace(settings.Address)))
                || (branch is not null && request.PickupLocationId is not null && request.PickupLocationId != $"branch-{branch.Id}"))
                throw ApiException.Invalid("Choose an available pickup location.");
            address = new Address { UserId = userId, AddressLine1 = branch?.Address ?? settings.Address!, City = branch?.City ?? settings.City };
        }
        else
        {
            var saved = await db.Addresses.AsNoTracking()
                .SingleOrDefaultAsync(a => a.Id == request.AddressId && a.UserId == userId)
                ?? throw ApiException.Missing("Choose one of your saved addresses.");
            // Keep the order's recipient and destination independent of later address book changes.
            address = new Address {
                UserId = userId, AddressLine1 = saved.AddressLine1, AddressLine2 = saved.AddressLine2,
                City = saved.City, District = saved.District, PostalCode = saved.PostalCode
            };
        }
        address.RecipientName = request.RecipientName.Trim();
        address.PhoneNumber = request.PhoneNumber.Trim();

        Cart? cart = null;
        List<CheckoutCartItem> selection;
        if (request.FromCart)
        {
            cart = await db.Carts.Include(c => c.Items).SingleOrDefaultAsync(c => c.UserId == userId);
            if (cart is null || cart.Items.Count == 0) throw ApiException.Invalid("Your cart is empty.");
            var reviewed = request.CartItems;
            if (request.ProductId.HasValue || reviewed is null || reviewed.Count == 0
                || reviewed.Select(i => new { i.ProductId, i.ProductVariantId }).Distinct().Count() != reviewed.Count
                || reviewed.Any(i => !cart.Items.Any(actual => actual.ProductId == i.ProductId && actual.ProductVariantId == i.ProductVariantId && actual.Quantity == i.Quantity)))
                throw ApiException.Conflict("Your cart changed. Refresh checkout and review its items.");
            selection = reviewed.ToList();
        }
        else
        {
            if (!request.ProductId.HasValue) throw ApiException.Invalid("Choose a product to checkout.");
            selection = [new CheckoutCartItem { ProductId = request.ProductId.Value, ProductVariantId = request.ProductVariantId, Quantity = request.Quantity }];
        }
        var orderItems = new List<OrderItem>();
        var deliveryProducts = new List<Product>();
        var preparationHours = 0;
        foreach (var item in selection.OrderBy(i => i.ProductId))
        {
            var product = await CommerceLocks.ProductAsync(db, item.ProductId);
            deliveryProducts.Add(product);
            if (item.Quantity is < 1 or > 100 || !product.IsActive || product.Price <= 0
                || (product.IsPerishable && product.ExpiresAt.HasValue && product.ExpiresAt <= DateTime.UtcNow))
                throw ApiException.Conflict("A product is unavailable or has insufficient stock. Review your cart.");
            var variantSelection = await VariantCommerce.ResolveAsync(db, product, item.ProductVariantId, item.Quantity);
            var price = variantSelection.Price;
            var assignment = await BranchInventory.ReserveAsync(db, product, branch, pickup, item.Quantity);
            preparationHours = Math.Max(preparationHours, assignment?.PreparationHours ?? 0);
            if (variantSelection.Variant is not null) variantSelection.Variant.StockQuantity -= item.Quantity;
            orderItems.Add(new OrderItem { ProductId = product.Id, ProductVariantId = item.ProductVariantId, CustomizationDetails = variantSelection.Label, BranchProductId = assignment?.Id, ProductName = product.Name + (variantSelection.Label is null ? "" : " — " + variantSelection.Label), Quantity = item.Quantity,
                UnitPrice = price, LineTotal = price * item.Quantity });
        }
        var requestedAt = pickup ? BranchInventory.PickupTime(request.RequestedDeliveryAt, preparationHours)
            : await deliveryOptions.ValidateAsync(deliveryProducts, request.DeliveryOption, request.RequestedDeliveryAt, preparationHours);
        if (!pickup) requestedAt = await pricingService.ResolveCheckoutTimeAsync(branch, deliveryProducts, request.DeliveryOption,
            requestedAt, request.RequestedDeliveryAt.HasValue || request.DeliveryOption is "Scheduled" or "Surprise");
        if (request.DeliveryOption == "Surprise" && string.IsNullOrWhiteSpace(request.GiftMessage))
            throw ApiException.Invalid("Enter a gift message for Surprise delivery.");
        var subtotal = orderItems.Sum(i => i.LineTotal);
        decimal fee = 0m;
        decimal? verifiedDistance = null;
        int? ruleId = null;
        if (!pickup)
        {
            var calculated = await pricingService.CalculateCheckoutDeliveryFeeAsync(
                branch, request.DeliveryOption, requestedAt, address, deliveryProducts);
            fee = calculated.Fee;
            verifiedDistance = calculated.VerifiedDistanceKm;
            ruleId = calculated.RuleId;
        }
        var total = subtotal + fee;
        if (total != request.ExpectedTotal)
            throw ApiException.Conflict("Prices or delivery charges changed. Refresh checkout and review the updated total.");

        db.Addresses.Add(address);
        await db.SaveChangesAsync();
        var notes = reference + "\nFulfillment: " + request.Fulfillment
            + (request.Fulfillment == "Gift" ? "\nGift recipient: " + address.RecipientName + "\nRecipient phone: " + address.PhoneNumber
                + "\nGift delivery address: " + address.AddressLine1 + (string.IsNullOrWhiteSpace(address.AddressLine2) ? "" : ", " + address.AddressLine2) + ", " + address.City : "")
            + (pickup ? "\nPickup: " + (branch?.Name ?? settings.StoreName) + ", " + address.AddressLine1 + ", " + address.City : "")
            + (!string.IsNullOrWhiteSpace(request.GiftMessage) && request.Fulfillment == "Gift" ? "\nGift message: " + request.GiftMessage.Trim() : "")
            + (!string.IsNullOrWhiteSpace(request.CustomerNote) ? "\nInstructions: " + request.CustomerNote.Trim() : "");
        var order = new Order {
            UserId = userId, SessionVersion = session.Version, AddressId = address.Id,
            CustomerNote = notes, RequestedDeliveryAt = requestedAt,
            DeliveryOption = pickup ? "Standard" : request.DeliveryOption ?? (request.RequestedDeliveryAt.HasValue ? "Scheduled" : "Standard"),
            Subtotal = subtotal, DeliveryFee = fee, TotalAmount = total,
            DeliveryDistanceKm = verifiedDistance, DeliveryRuleId = ruleId,
            Items = orderItems
        };
        BranchInventory.Snapshot(order, branch, pickup);
        if (cart is not null)
        {
            var purchasedIds = selection.Select(i => (i.ProductId, i.ProductVariantId)).ToHashSet();
            db.CartItems.RemoveRange(cart.Items.Where(i => purchasedIds.Contains((i.ProductId, i.ProductVariantId))));
            cart.UpdatedAt = DateTime.UtcNow;
        }
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        if (!pickup) db.Deliveries.Add(new Delivery {
            OrderId = order.Id, DeliveryMethod = "Own", DeliveryFee = fee, ScheduledAt = order.RequestedDeliveryAt
        });
        db.Notifications.Add(new Notification {
            UserId = userId, OrderId = order.Id, Type = "Order", Title = "Order placed",
            Message = pickup ? "Your pickup order has been placed." : "Your delivery order has been placed."
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Created($"/api/orders/{order.Id}", order);
    }
}
