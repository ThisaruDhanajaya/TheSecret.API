
namespace TheSecret.Models.DTOs.Analytics;

public sealed class RevenuePointResponse
{
    public DateTime Date { get; init; }

    public decimal Revenue { get; init; }

    public int PaymentCount { get; init; }
}
