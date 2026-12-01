
namespace TheSecret.Models.DTOs.Reports;

public sealed class SalesReportResponse
{
    public DateTime Date { get; init; }
    public int OrderCount { get; init; }
    public decimal TotalSales { get; init; }
}
