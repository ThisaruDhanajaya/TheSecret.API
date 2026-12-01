using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Products;

public sealed class ProductRequest : IValidatableObject
{
    [Required]
    [StringLength(200)]
    public string Name { get; init; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; init; }

    [Range(typeof(decimal), "0.01", "1000000000")]
    public decimal Price { get; init; }

    [Range(0, int.MaxValue)]
    public int? StockQuantity { get; init; }
    [MaxLength(100)] public List<TheSecret.Models.DTOs.Branches.BranchProductRequest>? Branches { get; init; }

    [Required]
    [StringLength(50)]
    public string SKU { get; init; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int CategoryId { get; init; }
    [Range(1, int.MaxValue)] public int? SubCategoryId { get; init; }
    [Range(1, int.MaxValue)] public int? ProductTypeId { get; init; }

    public bool IsCustomizable { get; init; }

    public bool IsActive { get; init; } = true;

    // Null preserves the image for older clients; an empty string clears the primary image.
    [StringLength(500)]
    [RegularExpression(@"^(https?://|/(?!/))[^\s\\]+$")]
    public string? ImageUrl { get; init; }

    public bool IsPerishable { get; init; }
    public DateTime? ManufacturedAt { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public bool IsDealOfWeek { get; init; }
    [Range(typeof(decimal), "0.01", "1000000000")]
    public decimal? DealPrice { get; init; }
    public DateTime? DealStartDate { get; init; }
    public DateTime? DealEndDate { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (IsDealOfWeek && (!DealPrice.HasValue || DealPrice >= Price))
            yield return new ValidationResult("Weekly deal price must be positive and lower than the regular price.", new[] { nameof(DealPrice) });
        if (DealStartDate.HasValue && DealEndDate.HasValue && Utc(DealEndDate.Value) <= Utc(DealStartDate.Value))
            yield return new ValidationResult("Deal end must be later than its start.", new[] { nameof(DealEndDate) });
        if (DealPrice.HasValue && decimal.Round(DealPrice.Value, 2) != DealPrice.Value)
            yield return new ValidationResult("Deal price supports at most two decimal places.", new[] { nameof(DealPrice) });
        if (!IsPerishable && (ManufacturedAt.HasValue || ExpiresAt.HasValue))
            yield return new ValidationResult("Enable expiry tracking when providing product dates.", new[] { nameof(IsPerishable) });

        if (IsPerishable)
        {
            if (!ManufacturedAt.HasValue || !ExpiresAt.HasValue)
                yield return new ValidationResult("Manufacturing and expiry dates are required.",
                    new[] { nameof(ManufacturedAt), nameof(ExpiresAt) });
            else if (Utc(ExpiresAt.Value) <= Utc(ManufacturedAt.Value))
                yield return new ValidationResult("Expiry date must be after manufacturing date.",
                    new[] { nameof(ManufacturedAt), nameof(ExpiresAt) });
        }
    }

    // A timestamp without an offset has UTC semantics throughout the product API.
    internal static DateTime Utc(DateTime value) => value.Kind == DateTimeKind.Unspecified
        ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();
}

