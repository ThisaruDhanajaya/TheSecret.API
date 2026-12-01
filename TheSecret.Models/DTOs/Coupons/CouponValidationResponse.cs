
namespace TheSecret.Models.DTOs.Coupons;

public sealed class CouponValidationResponse
{
    public bool IsValid { get; init; }
    public string Message { get; init; } = "";
    public string? Code { get; init; }
    public decimal Subtotal { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal TotalAfterDiscount { get; init; }
}
