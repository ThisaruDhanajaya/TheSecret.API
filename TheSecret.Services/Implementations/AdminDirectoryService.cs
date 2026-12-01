using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Payments;
using TheSecret.Models.DTOs.Users;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class AdminDirectoryService(ApplicationDbContext db) : IAdminDirectoryService
{
    public async Task<IReadOnlyList<AdminCustomerResponse>> CustomersAsync(CancellationToken cancellationToken)
    {
        var currency = await db.StoreSettings.AsNoTracking().Where(s => s.Id == 1)
            .Select(s => s.Currency).SingleOrDefaultAsync(cancellationToken) ?? "LKR";
        return await db.Users.AsNoTracking().Where(user => user.Role == "Customer")
            .OrderByDescending(user => user.CreatedAt).ThenByDescending(user => user.Id)
            .Select(user => new AdminCustomerResponse(
                user.Id, user.FullName, user.Email, user.PhoneNumber, user.IsActive, user.CreatedAt,
                db.Orders.Count(order => order.UserId == user.Id),
                db.Orders.Where(order => order.UserId == user.Id && order.Status != "Cancelled"
                    && db.Payments.Any(payment => payment.OrderId == order.Id && payment.Status == "Paid" && payment.Currency == currency))
                    .Sum(order => (decimal?)order.TotalAmount) ?? 0m, currency))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdminPaymentResponse>> PaymentsAsync(CancellationToken cancellationToken) =>
        await (from payment in db.Payments.AsNoTracking()
               join order in db.Orders.AsNoTracking() on payment.OrderId equals order.Id
               join user in db.Users.AsNoTracking() on order.UserId equals user.Id
               orderby payment.CreatedAt descending, payment.Id descending
               select new AdminPaymentResponse(
                   payment.Id, payment.OrderId, user.FullName, payment.Amount, payment.Currency,
                   payment.Method, payment.Status, payment.TransactionReference,
                   payment.CreatedAt, payment.PaidAt))
            .ToListAsync(cancellationToken);
}
