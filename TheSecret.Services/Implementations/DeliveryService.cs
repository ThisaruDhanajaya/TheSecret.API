using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class DeliveryService(ApplicationDbContext db, IDeliveryOptionsService deliveryOptions) : IDeliveryService
{
    private IQueryable<Delivery> DispatchQueue() => db.Deliveries.AsNoTracking()
        .Where(d => d.Order.Fulfillment != "Pickup" && (d.Order.Status == "Ready"
            || d.Order.Status == "OutForDelivery" || d.Order.Status == "Delivered"
            || (d.Order.Status == "Cancelled" && d.Status == "Cancelled")));
    public async Task<IReadOnlyList<Delivery>> GetAllAsync() => await DispatchQueue().OrderByDescending(delivery => delivery.Id).ToListAsync();
    public async Task<IReadOnlyList<Delivery>> GetPendingAsync() => await DispatchQueue()
        .Where(delivery => delivery.Status != "Delivered" && delivery.Status != "Cancelled").OrderBy(delivery => delivery.Id).ToListAsync();
    public Task<Delivery?> GetByOrderIdAsync(int orderId, int userId) => db.Deliveries.AsNoTracking()
        .SingleOrDefaultAsync(delivery => delivery.OrderId == orderId && delivery.Order.UserId == userId);

    public async Task<Delivery> CreateAsync(CreateDeliveryRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var order = await CommerceLocks.OrderAsync(db, request.OrderId);
        if (order.Fulfillment == "Pickup") throw ApiException.Conflict("Pickup orders do not dispatch a delivery.");
        if (order.Status != "Ready") throw ApiException.Conflict("Order must be Ready before creating a delivery.");
        if (await db.Deliveries.AnyAsync(delivery => delivery.OrderId == order.Id)) throw ApiException.Conflict("A delivery already exists for this order.");
        // Existing accepted orders keep their promised time even if category settings later change.
        // A new admin time is a reschedule and must satisfy current settings.
        if (request.ScheduledAt.HasValue && request.ScheduledAt.Value.ToUniversalTime() != order.RequestedDeliveryAt)
        {
            var productIds = await db.OrderItems.Where(i => i.OrderId == order.Id).Select(i => i.ProductId).ToArrayAsync();
            var products = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).ToListAsync();
            var hours = await db.OrderItems.Where(i => i.OrderId == order.Id && i.BranchProductId.HasValue)
                .Select(i => i.BranchProduct!.PreparationHours).DefaultIfEmpty().MaxAsync();
            order.RequestedDeliveryAt = await deliveryOptions.ValidateAsync(products, order.DeliveryOption, request.ScheduledAt, hours);
        }
        var delivery = new Delivery { OrderId = order.Id, DeliveryMethod = request.DeliveryMethod,
            ScheduledAt = request.ScheduledAt?.ToUniversalTime() ?? order.RequestedDeliveryAt, DeliveryFee = order.DeliveryFee };
        db.Deliveries.Add(delivery);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return delivery;
    }

    public async Task<bool> AssignAsync(int deliveryId, AssignDeliveryRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var delivery = await Lock(deliveryId);
        if (delivery is null) return false;
        var order = await db.Orders.SingleAsync(o => o.Id == delivery.OrderId);
        if (order.Status != "Ready") throw ApiException.Conflict("Order must be Ready before assigning a rider.");
        if (delivery.Status is not ("Pending" or "Assigned" or "Failed")) throw ApiException.Conflict("This delivery cannot be reassigned.");
        if (request.DeliveryStaffId.HasValue)
        {
            var staff = await db.DeliveryStaff.SingleOrDefaultAsync(s => s.Id == request.DeliveryStaffId && !s.IsDeleted && s.IsActive)
                ?? throw ApiException.Invalid("Select an active delivery staff member.");
            if (delivery.DeliveryMethod != "Own") throw ApiException.Invalid("Registered staff can only be assigned to own deliveries.");
            delivery.RiderName = staff.FullName;
            delivery.RiderPhone = staff.Phone;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.RiderName) || string.IsNullOrWhiteSpace(request.RiderPhone))
                throw ApiException.Invalid("Select a staff member or enter the rider name and phone.");
            delivery.RiderName = request.RiderName.Trim();
            delivery.RiderPhone = request.RiderPhone.Trim();
        }
        delivery.DeliveryStaffId = request.DeliveryStaffId;
        delivery.ExternalProvider = request.ExternalProvider?.Trim();
        delivery.TrackingReference = request.TrackingReference?.Trim();
        delivery.Status = "Assigned";
        delivery.PickedUpAt = null;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task<bool> UpdateStatusAsync(int deliveryId, string status)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var delivery = await Lock(deliveryId);
        if (delivery is null) return false;
        if (delivery.Status == status) return true;
        var allowed = delivery.Status switch
        {
            "Pending" => status == "Cancelled",
            "Assigned" => status is "PickedUp" or "Failed" or "Cancelled",
            "PickedUp" => status is "OutForDelivery" or "Failed",
            "OutForDelivery" => status is "Delivered" or "Failed",
            "Failed" => status == "Cancelled",
            _ => false
        };
        if (!allowed) throw ApiException.Conflict("Invalid delivery status transition. Assign a rider before pickup.");
        var order = await db.Orders.SingleAsync(order => order.Id == delivery.OrderId);
        if (order.Status == "Cancelled") throw ApiException.Conflict("Order is cancelled.");
        if (status != "Cancelled" && order.Status is not ("Ready" or "OutForDelivery"))
            throw ApiException.Conflict("Order must be Ready before delivery can progress.");
        if (status == "PickedUp" && order.Status != "Ready") throw ApiException.Conflict("Order must be Ready before pickup.");
        var now = DateTime.UtcNow;
        if (status == "PickedUp") delivery.PickedUpAt = now;
        if (status == "Cancelled") await OrderService.Cancel(db, order, customer: false);
        if (status == "Failed") order.Status = "Ready";
        if (status == "OutForDelivery") order.Status = "OutForDelivery";
        if (status == "Delivered")
        {
            await OrderPaymentCompletion.VerifyAsync(db, order, now);
            await BranchInventory.ReleaseAsync(db, order, completed: true);
            order.Status = "Delivered";
            delivery.DeliveredAt = now;
        }
        delivery.Status = status;
        db.Notifications.Add(new Notification { UserId = order.UserId, OrderId = order.Id, Type = "Delivery",
            Title = "Delivery updated", Message = $"Your delivery is now {status}." });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    private async Task<Delivery?> Lock(int deliveryId)
    {
        var orderId = await db.Deliveries.Where(delivery => delivery.Id == deliveryId).Select(delivery => (int?)delivery.OrderId).SingleOrDefaultAsync();
        if (orderId is null) return null;
        await CommerceLocks.OrderAsync(db, orderId.Value);
        return await db.Deliveries.SingleOrDefaultAsync(delivery => delivery.Id == deliveryId);
    }
}
