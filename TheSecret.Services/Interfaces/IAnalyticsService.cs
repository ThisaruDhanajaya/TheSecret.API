
using TheSecret.Models.DTOs.Analytics;

namespace TheSecret.Services.Interfaces;

public interface IAnalyticsService
{
    Task<IReadOnlyList<RevenuePointResponse>> GetRevenueAsync(
        DateTime startDate,
        DateTime endDate);

    Task<IReadOnlyList<CategorySalesResponse>> GetCategorySalesAsync(
        DateTime startDate,
        DateTime endDate);

    Task<IReadOnlyList<TopProductResponse>> GetTopProductsAsync(
        DateTime startDate,
        DateTime endDate);

    Task<OrderStatisticsResponse> GetOrderStatisticsAsync(
        DateTime startDate,
        DateTime endDate);
}
