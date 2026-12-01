using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

internal static class OrderPaymentCompletion
{
    // Called inside the existing order-locked completion transaction.
    public static async Task VerifyAsync(ApplicationDbContext db, Order order, DateTime now)
    {
        if (order.PaymentStatus is "ReviewRequired" or "Chargeback")
            throw ApiException.Conflict("Payment must be reviewed before this order can be completed.");
        var cod = await db.Payments.SingleOrDefaultAsync(p => p.OrderId == order.Id && p.Method == "COD" && p.Status == "Pending");
        var paid = await db.Payments.AnyAsync(p => p.OrderId == order.Id && p.Status == "Paid");
        if (cod is null && !paid) throw ApiException.Conflict("Order needs a verified paid payment or a COD payment before completion.");
        // Delivery and cash reconciliation are separate actions. Pending COD allows
        // fulfillment; only ConfirmCodAsync records collection and marks it Paid.
        order.PaymentStatus = paid ? "Paid" : "Pending";
    }
}
