
namespace TheSecret.Models.DTOs.Reports;

public sealed class DeliveryReportResponse
{
    public string DeliveryMethod { get; init; } = "";
    public int DeliveryCount { get; init; }
    public decimal DeliveryRevenue { get; init; }
}
