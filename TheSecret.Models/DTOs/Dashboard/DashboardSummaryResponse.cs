
namespace TheSecret.Models.DTOs.Dashboard;

public sealed class DashboardSummaryResponse
{
    public string Currency { get; init; } = "LKR";
    public int TotalProducts { get; init; }

    public int TotalOrders { get; init; }

    public int TotalCustomers { get; init; }

    public decimal TotalRevenue { get; init; }

    public int PendingOrders { get; init; }

    public int PendingDeliveries { get; init; }
}
