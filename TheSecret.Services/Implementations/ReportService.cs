using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Reports;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class ReportService(ApplicationDbContext db) : IReportService
{
    public async Task<IReadOnlyList<SalesReportResponse>> GetSalesAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        ValidateRange(start, end, cancellationToken);
        // Aggregate in SQL and use EXISTS so multiple payments do not multiply orders.
        var days = await db.Orders.AsNoTracking()
            .Where(order => order.CreatedAt >= start && order.CreatedAt < end
                && order.Status != "Cancelled"
                && db.Payments.Any(payment => payment.OrderId == order.Id && payment.Status == "Paid"))
            .GroupBy(order => order.CreatedAt.Date)
            .OrderBy(group => group.Key)
            .Select(group => new { Date = group.Key, OrderCount = group.Count(), TotalSales = group.Sum(order => order.TotalAmount) })
            .ToListAsync(cancellationToken);

        return days.Select(day => new SalesReportResponse
        {
            Date = DateTime.SpecifyKind(day.Date, DateTimeKind.Utc),
            OrderCount = day.OrderCount,
            TotalSales = day.TotalSales
        }).ToArray();
    }

    public async Task<IReadOnlyList<ProductSalesReportResponse>> GetProductSalesAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        ValidateRange(start, end, cancellationToken);
        var sales = from item in db.OrderItems.AsNoTracking()
                    join order in db.Orders on item.OrderId equals order.Id
                    where order.CreatedAt >= start && order.CreatedAt < end && order.Status != "Cancelled"
                        && db.Payments.Any(payment => payment.OrderId == order.Id && payment.Status == "Paid")
                    group item by new { item.ProductId, item.ProductName } into product
                    select new
                    {
                        product.Key.ProductId,
                        product.Key.ProductName,
                        QuantitySold = product.Sum(item => (long)item.Quantity),
                        Revenue = product.Sum(item => item.LineTotal)
                    };

        return await sales.OrderByDescending(product => product.QuantitySold)
            .ThenByDescending(product => product.Revenue)
            .ThenBy(product => product.ProductId)
            .ThenBy(product => product.ProductName)
            .Select(product => new ProductSalesReportResponse
            {
                ProductId = product.ProductId, ProductName = product.ProductName,
                QuantitySold = product.QuantitySold, Revenue = product.Revenue
            }).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentReportResponse>> GetPaymentsAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        ValidateRange(start, end, cancellationToken);
        return await db.Payments.AsNoTracking()
            .Where(payment => payment.Status == "Paid" && payment.PaidAt >= start && payment.PaidAt < end)
            .GroupBy(payment => payment.Method)
            .OrderBy(group => group.Key)
            .Select(group => new PaymentReportResponse
            {
                PaymentMethod = group.Key, TransactionCount = group.Count(), TotalAmount = group.Sum(payment => payment.Amount)
            }).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DeliveryReportResponse>> GetDeliveriesAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        ValidateRange(start, end, cancellationToken);
        return await db.Deliveries.AsNoTracking()
            .Where(delivery => delivery.DeliveredAt >= start && delivery.DeliveredAt < end && delivery.Status == "Delivered")
            .GroupBy(delivery => delivery.DeliveryMethod)
            .OrderBy(group => group.Key)
            .Select(group => new DeliveryReportResponse
            {
                DeliveryMethod = group.Key, DeliveryCount = group.Count(), DeliveryRevenue = group.Sum(delivery => delivery.DeliveryFee)
            }).ToListAsync(cancellationToken);
    }

    private static void ValidateRange(DateTime start, DateTime end, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (start >= end) throw new ArgumentException("Invalid date range.");
    }
}
