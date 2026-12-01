
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Coupons;

public sealed class CouponRequest : IValidatableObject
{
    [Required, MaxLength(50)]
    public string Code { get; init; } = "";

    [Required]
    [RegularExpression("^(Percentage|Fixed)$")]
    public string DiscountType { get; init; } = "";

    [Range(typeof(decimal), "0.01", "100000000")]
    public decimal DiscountValue { get; init; }

    [Range(typeof(decimal), "0", "100000000")]
    public decimal MinimumOrderAmount { get; init; }

    public decimal? MaximumDiscountAmount { get; init; }

    [Range(1, int.MaxValue)]
    public int? UsageLimit { get; init; }

    [Range(1, int.MaxValue)]
    public int? PerCustomerLimit { get; init; }

    public DateTime StartsAt { get; init; }

    public DateTime ExpiresAt { get; init; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext context)
    {
        if (ExpiresAt <= StartsAt)
            yield return new ValidationResult(
                "Expiry must be after start date.",
                new[] { nameof(ExpiresAt) });

        if (DiscountType == "Percentage" &&
            DiscountValue > 100)
            yield return new ValidationResult(
                "Percentage cannot exceed 100.",
                new[] { nameof(DiscountValue) });

        if (MaximumDiscountAmount <= 0)
            yield return new ValidationResult(
                "Maximum discount must be positive.",
                new[] { nameof(MaximumDiscountAmount) });
    }
}
