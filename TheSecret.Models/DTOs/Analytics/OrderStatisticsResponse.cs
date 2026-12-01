
namespace TheSecret.Models.DTOs.Analytics;

public sealed class OrderStatisticsResponse
{
    public int TotalOrders { get; init; }

    public int PendingOrders { get; init; }

    public int ConfirmedOrders { get; init; }

    public int DeliveredOrders { get; init; }

    public int CancelledOrders { get; init; }
}
