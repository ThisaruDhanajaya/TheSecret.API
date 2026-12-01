
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using TheSecret.Data.Context;
using TheSecret.API.DTOs.Returns;
using TheSecret.API.Models.Returns;

namespace TheSecret.API.Services.Returns;

public class ReturnManagementService
{
    private readonly ApplicationDbContext _db;
    private readonly ReturnPolicyService _policies;
    private readonly IReturnOrderGateway _orders;

    public ReturnManagementService(
        ApplicationDbContext db,
        ReturnPolicyService policies,
        IReturnOrderGateway orders)
    {
        _db = db;
        _policies = policies;
        _orders = orders;
    }

    private IQueryable<ProductReturn> Query() =>
        _db.ProductReturns
            .Include(x => x.Items)
            .Include(x => x.History)
            .Where(x => !x.IsDeleted);

    public async Task<object> EligibilityAsync(int orderId, string customerId)
    {
        var order = await _orders.GetOrderAsync(orderId);
        if (order is null || order.CustomerId != customerId) throw new KeyNotFoundException("Order not found.");
        var lines = await _db.OrderItems.AsNoTracking().Where(x => x.OrderId == orderId).Select(x => x.Id).ToListAsync();
        var result = new List<object>();
        foreach (var id in lines)
        {
            var line = await _orders.GetOrderItemAsync(orderId, id);
            if (line is null) continue;
            var policy = await _policies.ResolveAsync(line.ProductId, line.SubcategoryId, line.CategoryId);
            var used = await _db.ReturnItems.Where(x => x.OrderItemId == id && !x.ProductReturn.IsDeleted && x.ProductReturn.Status != ReturnStatus.Rejected && x.ProductReturn.Status != ReturnStatus.Cancelled).SumAsync(x => (int?)x.Quantity) ?? 0;
            var deadline = order.DeliveredAt?.AddDays(policy.ReturnDays);
            result.Add(new { orderItemId = id, line.ProductId, line.ProductName, remainingQuantity = Math.Max(0, line.Quantity - used), deadline,
                eligible = order.IsDelivered && deadline.HasValue && DateTime.UtcNow <= deadline && policy.IsReturnable && line.Quantity > used, policy });
        }
        return new { orderId, order.DeliveredAt, items = result };
    }

    public async Task<List<ProductReturn>> GetAllAsync(
        ReturnStatus? status,
        int page = 1,
        int pageSize = 20)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = Query().AsNoTracking();

        if (status.HasValue)
            query = query.Where(x => x.Status == status);

        return await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
    }

    public async Task<ProductReturn?> GetAsync(int id) =>
        await Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);

    public async Task<List<ProductReturn>> GetCustomerAsync(
        string customerId) =>
        await Query()
            .AsNoTracking()
            .Where(x => x.CustomerId == customerId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .ToListAsync();

    private async Task<ProductReturn> LoadAsync(int id)
    {
        return await Query().FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new KeyNotFoundException(
                "Return request not found.");
    }

    public async Task<object> GetAdminContextAsync(int id)
    {
        var request = await GetAsync(id) ?? throw new KeyNotFoundException("Return request not found.");
        var order = await _db.Orders.AsNoTracking().SingleAsync(x => x.Id == request.OrderId);
        var customer = await _db.Users.AsNoTracking().Where(x => x.Id == order.UserId)
            .Select(x => new { x.Id, x.FullName, x.Email, x.PhoneNumber }).SingleOrDefaultAsync();
        var address = await _db.Addresses.AsNoTracking().Where(x => x.Id == order.AddressId && x.UserId == order.UserId)
            .Select(x => new { x.RecipientName, x.PhoneNumber, x.AddressLine1, x.AddressLine2, x.City, x.District, x.PostalCode }).SingleOrDefaultAsync();
        var productIds = request.Items.Select(x => x.ProductId).ToList();
        var products = await _db.Products.AsNoTracking().Where(x => productIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Name, x.SKU, x.Description,
                ImageUrl = _db.ProductImages.Where(i => i.ProductId == x.Id).OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).Select(i => i.ImageUrl).FirstOrDefault() }).ToListAsync();
        return new { customer, address, products, order = new { order.Id, order.CreatedAt, order.Status, order.PaymentStatus, order.Fulfillment, order.BranchName, order.TotalAmount, order.Subtotal, order.DiscountAmount, order.DeliveryFee, order.CodFee } };
    }

    private void ChangeStatus(
        ProductReturn item,
        ReturnStatus next,
        string actor,
        string? notes)
    {
        var previous = item.Status;
        item.Status = next;
        item.UpdatedAt = DateTime.UtcNow;

        _db.ReturnStatusHistories.Add(
            new ReturnStatusHistory
            {
                ProductReturnId = item.Id,
                FromStatus = previous,
                ToStatus = next,
                ChangedBy = actor,
                Notes = notes
            });
    }

    private static bool ReasonAllowed(
        ReturnPolicy policy,
        ReturnReason reason) => reason switch
    {
        ReturnReason.Damaged => policy.AllowDamaged,
        ReturnReason.WrongItem => policy.AllowWrongItem,
        ReturnReason.Defective => policy.AllowDefective,
        ReturnReason.ChangeOfMind =>
            policy.AllowChangeOfMind,
        _ => false
    };

    public async Task<ProductReturn> CreateAsync(
        CreateReturnDto request,
        string customerId)
    {
        if (request.Items == null ||
            request.Items.Count == 0)
            throw new ArgumentException(
                "Select at least one item.");

        if (string.IsNullOrWhiteSpace(request.Description))
            throw new ArgumentException(
                "Return description is required.");

        if (request.Items.Select(x => x.OrderItemId)
            .Distinct().Count() != request.Items.Count)
            throw new ArgumentException(
                "Duplicate order items are not allowed.");

        if (!Enum.IsDefined(request.Reason)) throw new ArgumentException("Invalid return reason.");
        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable) : null;
        var order = await _orders.GetOrderAsync(request.OrderId)
            ?? throw new KeyNotFoundException(
                "Order not found.");

        if (order.CustomerId != customerId)
            throw new UnauthorizedAccessException(
                "This is not your order.");

        if (!order.IsDelivered || order.DeliveredAt == null)
            throw new InvalidOperationException(
                "Only delivered orders can be returned.");

        var returnRequest = new ProductReturn
        {
            OrderId = order.OrderId,
            CustomerId = customerId,
            ReturnNumber = "RET-" +
                Guid.NewGuid().ToString("N")[..12].ToUpper(),
            Reason = request.Reason,
            Description = request.Description,
            DeliveredAt = order.DeliveredAt,
            Status = ReturnStatus.Requested
        };

        foreach (var requestedItem in request.Items)
        {
            if (requestedItem.Quantity <= 0)
                throw new ArgumentException("Invalid quantity.");

            var orderItem = await _orders.GetOrderItemAsync(
                request.OrderId,
                requestedItem.OrderItemId)
                ?? throw new KeyNotFoundException(
                    "Order item not found.");

            var policy = await _policies.ResolveAsync(
                orderItem.ProductId,
                orderItem.SubcategoryId,
                orderItem.CategoryId);

            if (!policy.IsReturnable)
                throw new InvalidOperationException(
                    $"{orderItem.ProductName} is not returnable.");

            if (!ReasonAllowed(policy, request.Reason))
                throw new InvalidOperationException(
                    "Return reason is not permitted.");

            // Deadline is based on delivery date, in UTC.
            var deadline = order.DeliveredAt.Value
                .AddDays(policy.ReturnDays);

            if (DateTime.UtcNow > deadline)
                throw new InvalidOperationException(
                    $"Return deadline expired for {orderItem.ProductName}.");

            if (policy.RequiresImages &&
                (requestedItem.EvidenceImages == null ||
                 requestedItem.EvidenceImages.Count == 0))
                throw new InvalidOperationException(
                    "Product evidence is required.");

            var alreadyRequested = await _db.ReturnItems
                .Where(x =>
                    x.OrderItemId == orderItem.OrderItemId &&
                    !x.ProductReturn.IsDeleted &&
                    x.ProductReturn.Status != ReturnStatus.Rejected &&
                    x.ProductReturn.Status != ReturnStatus.Cancelled)
                .SumAsync(x => (int?)x.Quantity) ?? 0;

            if (requestedItem.Quantity >
                orderItem.Quantity - alreadyRequested)
                throw new InvalidOperationException(
                    "Return quantity exceeds remaining quantity.");

            if (requestedItem.EvidenceImages is { Count: > 10 } || requestedItem.EvidenceImages?.Any(x => !TheSecret.Services.Implementations.CakeRequestService.ValidImage(x)) == true)
                throw new ArgumentException("Use up to ten uploaded evidence images.");
            returnRequest.Items.Add(new ReturnItem
            {
                OrderItemId = orderItem.OrderItemId,
                ProductId = orderItem.ProductId,
                ProductName = orderItem.ProductName,
                Quantity = requestedItem.Quantity,
                UnitPrice = orderItem.PaidUnitAmount,
                AllowedReturnDays = policy.ReturnDays,
                AllowsReplacement = policy.AllowReplacement,
                AllowsPartialRefund = policy.AllowPartialRefund,
                RequiresPickup = policy.RequiresPickup,
                EvidenceImagesJson = JsonSerializer.Serialize(
                    requestedItem.EvidenceImages ?? new())
            });
        }

        _db.ProductReturns.Add(returnRequest);
        await _db.SaveChangesAsync();

        _db.ReturnStatusHistories.Add(new ReturnStatusHistory
        {
            ProductReturnId = returnRequest.Id,
            FromStatus = null,
            ToStatus = ReturnStatus.Requested,
            ChangedBy = customerId,
            Notes = "Customer created return request."
        });

        await _db.SaveChangesAsync();
        if (transaction is not null) await transaction.CommitAsync();
        return returnRequest;
    }

    public async Task<ProductReturn> ReviewAsync(
        int id,
        ReviewReturnDto request,
        string adminId)
    {
        var item = await LoadAsync(id);

        if (item.Status != ReturnStatus.Requested &&
            item.Status != ReturnStatus.UnderReview)
            throw new InvalidOperationException(
                "This return cannot be reviewed.");

        if (string.IsNullOrWhiteSpace(request.Notes))
            throw new ArgumentException(
                "Review notes are required.");

        item.ReviewedBy = adminId;
        item.ReviewedAt = DateTime.UtcNow;
        item.AdminNotes = request.Notes;

        if (request.Approve)
        {
            ChangeStatus(item, ReturnStatus.Approved,
                adminId, request.Notes);
        }
        else
        {
            item.RejectionReason = request.Notes;
            ChangeStatus(item, ReturnStatus.Rejected,
                adminId, request.Notes);
        }

        await _db.SaveChangesAsync();
        return item;
    }

    public async Task<ProductReturn> SchedulePickupAsync(
        int id,
        ReturnPickupDto request,
        string adminId)
    {
        var item = await LoadAsync(id);

        if (item.Status != ReturnStatus.Approved)
            throw new InvalidOperationException(
                "Return must be approved first.");

        if (request.ScheduledAt <= DateTime.UtcNow)
            throw new ArgumentException(
                "Pickup time must be in the future.");

        if (!int.TryParse(request.DeliveryPersonId, out var staffId) ||
            !await _db.DeliveryStaff.AnyAsync(x => x.Id == staffId && x.IsActive && !x.IsDeleted))
            throw new ArgumentException("Select active delivery staff for pickup.");

        item.DeliveryPersonId = request.DeliveryPersonId;
        item.PickupAddress = request.PickupAddress;
        item.PickupScheduledAt = request.ScheduledAt;

        ChangeStatus(item, ReturnStatus.PickupScheduled,
            adminId, "Return pickup scheduled.");

        await _db.SaveChangesAsync();
        return item;
    }

    public async Task<ProductReturn> MarkCollectedAsync(
        int id,
        string actor)
    {
        var item = await LoadAsync(id);

        if (item.Status != ReturnStatus.PickupScheduled)
            throw new InvalidOperationException(
                "Pickup has not been scheduled.");

        item.CollectedAt = DateTime.UtcNow;

        ChangeStatus(item, ReturnStatus.Collected,
            actor, "Returned product collected.");

        await _db.SaveChangesAsync();
        return item;
    }

    public async Task<ProductReturn> InspectAsync(
        int id,
        ReturnInspectionDto request,
        string adminId)
    {
        var item = await LoadAsync(id);

        if (item.Status != ReturnStatus.Collected &&
            item.Status != ReturnStatus.Approved)
            throw new InvalidOperationException(
                "Return is not ready for inspection.");

        if (item.Items.Any(x => x.RequiresPickup) && item.Status != ReturnStatus.Collected)
            throw new InvalidOperationException("The returned products must be collected before inspection.");
        if (request.Resolution == ReturnResolution.Replacement && item.Items.Any(x => !x.AllowsReplacement))
            throw new ArgumentException("The return policy does not allow replacement.");
        if (request.Resolution == ReturnResolution.PartialRefund && item.Items.Any(x => !x.AllowsPartialRefund))
            throw new ArgumentException("The return policy does not allow partial refunds.");
        var maximumRefund = item.Items.Sum(
            x => x.Quantity * x.UnitPrice);

        if (request.RefundAmount < 0 ||
            request.RefundAmount > maximumRefund)
            throw new ArgumentException(
                "Refund amount is outside allowed limits.");

        if (!Enum.IsDefined(request.Resolution) || request.Resolution == ReturnResolution.None)
            throw new ArgumentException(
                "Select a resolution.");

        if (request.Resolution == ReturnResolution.FullRefund &&
            request.RefundAmount != maximumRefund)
            throw new ArgumentException(
                "Full refund must equal the returnable amount.");

        if (request.Resolution == ReturnResolution.PartialRefund &&
            (request.RefundAmount <= 0 ||
             request.RefundAmount >= maximumRefund))
            throw new ArgumentException(
                "Invalid partial refund amount.");

        if (request.Resolution is ReturnResolution.Replacement
            or ReturnResolution.NoRefund &&
            request.RefundAmount != 0)
            throw new ArgumentException(
                "This resolution cannot include a refund amount.");

        item.InspectionNotes = request.InspectionNotes;
        item.InspectedAt = DateTime.UtcNow;
        item.Resolution = request.Resolution;
        item.RefundAmount = request.RefundAmount;

        ChangeStatus(item, ReturnStatus.Inspected,
            adminId, request.InspectionNotes);

        if (request.Resolution == ReturnResolution.Replacement)
        {
            ChangeStatus(item, ReturnStatus.ReplacementPending,
                adminId, "Replacement required.");
        }
        else if (request.RefundAmount > 0)
        {
            item.RefundStatus = ReturnRefundStatus.Pending;

            ChangeStatus(item, ReturnStatus.RefundPending,
                adminId, "Refund awaiting processing.");
        }
        else
        {
            ChangeStatus(item, ReturnStatus.Completed,
                adminId, "Inspection completed without refund.");
            item.CompletedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
        return item;
    }

    // Manual verification only. No money is transferred here.
    public async Task<ProductReturn> ConfirmManualRefundAsync(
        int id,
        ReturnRefundDto request,
        string adminId)
    {
        var item = await LoadAsync(id);

        if (item.Status is ReturnStatus.Refunded or ReturnStatus.Completed)
        {
            if (item.RefundStatus == ReturnRefundStatus.Paid && item.RefundReference == request.PaymentReference) return item;
            throw new InvalidOperationException("Refund has already been finalized.");
        }

        if (item.Status != ReturnStatus.RefundPending)
            throw new InvalidOperationException(
                "Refund is not pending.");

        if (string.IsNullOrWhiteSpace(request.PaymentReference))
            throw new ArgumentException(
                "Verified payment reference required.");

        // Before calling this method, verify the refund
        // against the actual payment/bank reconciliation.
        item.RefundReference = request.PaymentReference;
        item.RefundStatus = ReturnRefundStatus.Paid;

        ChangeStatus(item, ReturnStatus.Refunded,
            adminId, request.VerificationNotes);

        await _db.SaveChangesAsync();
        return item;
    }

    public async Task<ProductReturn> CompleteAsync(
        int id,
        string adminId)
    {
        var item = await LoadAsync(id);

        if (item.Status != ReturnStatus.Refunded &&
            item.Status != ReturnStatus.ReplacementPending)
            throw new InvalidOperationException(
                "Return is not ready to complete.");

        // For replacements, verify the new delivery externally
        // before invoking completion.
        item.CompletedAt = DateTime.UtcNow;

        ChangeStatus(item, ReturnStatus.Completed,
            adminId, "Return completed.");

        await _db.SaveChangesAsync();
        return item;
    }

    public async Task<ProductReturn> UpdateAsync(int id, UpdateReturnDetailsDto request, string customerId)
    {
        var item = await LoadAsync(id);
        if (item.CustomerId != customerId) throw new KeyNotFoundException("Return request not found.");
        if (item.Status != ReturnStatus.Requested) throw new InvalidOperationException("Only new return requests can be edited.");
        if (!Enum.IsDefined(request.Reason) || string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length is < 10 or > 2000)
            throw new ArgumentException("Select a valid reason and describe the return in 10 to 2000 characters.");
        if (request.EvidenceImages is null || request.EvidenceImages.Keys.Except(item.Items.Select(x => x.OrderItemId)).Any())
            throw new ArgumentException("Evidence must belong to the requested order items.");
        foreach (var line in item.Items)
        {
            var product = await _orders.GetOrderItemAsync(item.OrderId, line.OrderItemId) ?? throw new KeyNotFoundException("Order item not found.");
            var policy = await _policies.ResolveAsync(product.ProductId, product.SubcategoryId, product.CategoryId);
            if (!policy.IsReturnable || !ReasonAllowed(policy, request.Reason)) throw new ArgumentException("This reason is not allowed by the return policy.");
            if (request.EvidenceImages.TryGetValue(line.OrderItemId, out var images))
            {
                if (images is null || images.Count > 10 || images.Any(x => !TheSecret.Services.Implementations.CakeRequestService.ValidImage(x)) || (policy.RequiresImages && images.Count == 0))
                    throw new ArgumentException("Attach valid uploaded evidence images.");
                line.EvidenceImagesJson = JsonSerializer.Serialize(images);
            }
        }
        item.Reason = request.Reason; item.Description = request.Description.Trim(); item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(); return item;
    }
    public async Task CancelAsync(int id, string customerId)
    {
        var item = await LoadAsync(id);
        if (item.CustomerId != customerId) throw new KeyNotFoundException("Return request not found.");
        if (item.Status is not (ReturnStatus.Requested or ReturnStatus.UnderReview)) throw new InvalidOperationException("This return cannot be cancelled.");
        ChangeStatus(item, ReturnStatus.Cancelled, customerId, "Customer cancelled return.");
        await _db.SaveChangesAsync();
    }
    public async Task DeleteAsync(int id, string adminId)
    {
        var item = await LoadAsync(id);

        if (item.Status != ReturnStatus.Rejected &&
            item.Status != ReturnStatus.Cancelled)
            throw new InvalidOperationException(
                "Only rejected or cancelled requests can be archived.");

        item.IsDeleted = true;
        item.UpdatedAt = DateTime.UtcNow;

        _db.ReturnStatusHistories.Add(new ReturnStatusHistory
        {
            ProductReturnId = id,
            FromStatus = item.Status,
            ToStatus = item.Status,
            ChangedBy = adminId,
            Notes = "Return archived."
        });

        await _db.SaveChangesAsync();
    }
}






