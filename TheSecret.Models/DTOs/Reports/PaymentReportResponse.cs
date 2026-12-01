
namespace TheSecret.Models.DTOs.Reports;

public sealed class PaymentReportResponse
{
    public string PaymentMethod { get; init; } = "";
    public int TransactionCount { get; init; }
    public decimal TotalAmount { get; init; }
}
