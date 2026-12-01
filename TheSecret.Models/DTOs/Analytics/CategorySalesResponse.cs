
namespace TheSecret.Models.DTOs.Analytics;

public sealed class CategorySalesResponse
{
    public int CategoryId { get; init; }

    public string CategoryName { get; init; } = "";

    public decimal Revenue { get; init; }

    public int QuantitySold { get; init; }

    public decimal Percentage { get; init; }
}
