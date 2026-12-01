
namespace TheSecret.Models.DTOs.Reports;

public sealed class ProductSalesReportResponse
{
    public int ProductId { get; init; }
    public string ProductName { get; init; } = "";
    public long QuantitySold { get; init; }
    public decimal Revenue { get; init; }
}
