
namespace TheSecret.Models.DTOs.Analytics;

public sealed class TopProductResponse
{
    public int ProductId { get; init; }

    public string ProductName { get; init; } = "";

    public int QuantitySold { get; init; }

    public decimal Revenue { get; init; }
}
