
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Analytics;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class AnalyticsService : IAnalyticsService
{
    private readonly ApplicationDbContext _db;

    public AnalyticsService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<RevenuePointResponse>>
        GetRevenueAsync(DateTime startDate, DateTime endDate)
    {
        var currency = await CurrencyAsync();
        var payments = await _db.Payments
            .AsNoTracking()
            .Where(p =>
                p.Status == "Paid" && p.Currency == currency &&
                (p.PaidAt ?? p.CreatedAt) >= startDate &&
                (p.PaidAt ?? p.CreatedAt) < endDate)
            .Select(p => new { PaidAt = p.PaidAt ?? p.CreatedAt, p.Amount })
            .ToListAsync();

        return payments
            .GroupBy(p => p.PaidAt.Date)
            .OrderBy(g => g.Key)
            .Select(g => new RevenuePointResponse
            {
                Date = g.Key,
                Revenue = g.Sum(p => p.Amount),
                PaymentCount = g.Count()
            })
            .ToList();
    }

    public async Task<IReadOnlyList<CategorySalesResponse>>
        GetCategorySalesAsync(DateTime startDate, DateTime endDate)
    {
        var currency = await CurrencyAsync();
        var sales = await (
            from item in _db.OrderItems.AsNoTracking()
            join order in _db.Orders on item.OrderId equals order.Id
            join product in _db.Products on item.ProductId equals product.Id
            join category in _db.Categories on product.CategoryId equals category.Id
            where order.CreatedAt >= startDate
               && order.CreatedAt < endDate
               && order.Status != "Cancelled"
               && _db.Payments.Any(p =>
                   p.OrderId == order.Id && p.Status == "Paid" && p.Currency == currency)
            select new
            {
                category.Id,
                category.Name,
                item.Quantity,
                item.LineTotal
            }
        ).ToListAsync();

        var total = sales.Sum(s => s.LineTotal);

        return sales
            .GroupBy(s => new { s.Id, s.Name })
            .Select(g => new CategorySalesResponse
            {
                CategoryId = g.Key.Id,
                CategoryName = g.Key.Name,
                Revenue = g.Sum(x => x.LineTotal),
                QuantitySold = g.Sum(x => x.Quantity),
                Percentage = total == 0
                    ? 0
                    : Math.Round(g.Sum(x => x.LineTotal) * 100m / total, 2)
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();
    }

    public async Task<IReadOnlyList<TopProductResponse>>
        GetTopProductsAsync(DateTime startDate, DateTime endDate)
    {
        var currency = await CurrencyAsync();
        var sales = await (
            from item in _db.OrderItems.AsNoTracking()
            join order in _db.Orders on item.OrderId equals order.Id
            where order.CreatedAt >= startDate
               && order.CreatedAt < endDate
               && order.Status != "Cancelled"
               && _db.Payments.Any(p =>
                   p.OrderId == order.Id && p.Status == "Paid" && p.Currency == currency)
            select new
            {
                item.ProductId,
                item.ProductName,
                item.Quantity,
                item.LineTotal
            }
        ).ToListAsync();

        return sales
            .GroupBy(s => s.ProductId)
            .Select(g => new TopProductResponse
            {
                ProductId = g.Key,
                ProductName = g.First().ProductName,
                QuantitySold = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.LineTotal)
            })
            .OrderByDescending(x => x.QuantitySold)
            .Take(10)
            .ToList();
    }

    private async Task<string> CurrencyAsync() => await _db.StoreSettings.AsNoTracking()
        .Where(s => s.Id == 1).Select(s => s.Currency).SingleOrDefaultAsync() ?? "LKR";

    public async Task<OrderStatisticsResponse>
        GetOrderStatisticsAsync(DateTime startDate, DateTime endDate)
    {
        var orders = _db.Orders.AsNoTracking()
            .Where(o =>
                o.CreatedAt >= startDate &&
                o.CreatedAt < endDate);

        return new OrderStatisticsResponse
        {
            TotalOrders = await orders.CountAsync(),
            PendingOrders = await orders.CountAsync(o => o.Status == "Pending"),
            ConfirmedOrders = await orders.CountAsync(o => o.Status == "Confirmed"),
            DeliveredOrders = await orders.CountAsync(o => o.Status == "Delivered"),
            CancelledOrders = await orders.CountAsync(o => o.Status == "Cancelled")
        };
    }
}
