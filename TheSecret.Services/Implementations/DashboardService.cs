
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Dashboard;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class DashboardService : IDashboardService
{
    private readonly ApplicationDbContext _db;

    public DashboardService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<DashboardSummaryResponse> GetSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        var currency = await _db.StoreSettings.AsNoTracking().Where(s => s.Id == 1)
            .Select(s => s.Currency).SingleOrDefaultAsync(cancellationToken) ?? "LKR";
        var totalProducts = await _db.Products
            .CountAsync(cancellationToken);

        var totalOrders = await _db.Orders
            .CountAsync(cancellationToken);

        var totalCustomers = await _db.Users
            .CountAsync(
                u => u.Role == "Customer",
                cancellationToken);

        var totalRevenue = await _db.Payments
            .Where(p => p.Status == "Paid" && p.Currency == currency)
            .SumAsync(
                p => (decimal?)p.Amount,
                cancellationToken) ?? 0m;

        var pendingOrders = await _db.Orders
            .CountAsync(
                o => o.Status == "Pending",
                cancellationToken);

        var pendingDeliveries = await _db.Deliveries
            .CountAsync(
                d => d.Status == "Pending" && d.Order.Status == "Ready" && d.Order.Fulfillment != "Pickup",
                cancellationToken);

        return new DashboardSummaryResponse
        {
            Currency = currency,
            TotalProducts = totalProducts,
            TotalOrders = totalOrders,
            TotalCustomers = totalCustomers,
            TotalRevenue = totalRevenue,
            PendingOrders = pendingOrders,
            PendingDeliveries = pendingDeliveries
        };
    }
}
