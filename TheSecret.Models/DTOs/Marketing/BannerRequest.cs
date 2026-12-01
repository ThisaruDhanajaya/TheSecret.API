
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Marketing;

public sealed class BannerRequest : IValidatableObject
{
    [Required, MaxLength(150)]
    public string Title { get; init; } = "";

    [MaxLength(500)]
    public string? Subtitle { get; init; }

    [Required, MaxLength(1000)]
    public string ImageUrl { get; init; } = "";

    [MaxLength(1000)]
    public string? MobileImageUrl { get; init; }

    [MaxLength(1000)]
    public string? SecondaryImageUrl { get; init; }

    [MaxLength(500)]
    public string? LinkUrl { get; init; }

    [MaxLength(50)]
    public string? ButtonText { get; init; }

    [Required, MaxLength(30), RegularExpression(BannerPositions.Pattern)]
    public string Position { get; init; } = "Hero";

    [MaxLength(100)]
    public string? EyebrowText { get; init; }

    // Display copy only; product and checkout prices are calculated separately.
    [MaxLength(100)]
    public string? PriceText { get; init; }

    [Required, RegularExpression("^#[0-9A-Fa-f]{6}$")]
    public string BackgroundColor { get; init; } = "#FCEEF2";

    [Required, RegularExpression("^#[0-9A-Fa-f]{6}$")]
    public string TextColor { get; init; } = "#171A3B";

    public bool IsFullImage { get; init; }

    public bool IsActive { get; init; } = true;

    [Range(0, int.MaxValue)]
    public int DisplayOrder { get; init; }

    public DateTime StartsAt { get; init; }

    public DateTime ExpiresAt { get; init; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext context)
    {
        if (StartsAt == default || ExpiresAt == default || ExpiresAt <= StartsAt)
        {
            yield return new ValidationResult(
                "Valid start and expiry dates are required.",
                new[] { nameof(StartsAt), nameof(ExpiresAt) });
        }

        if (!IsFullImage && !string.IsNullOrWhiteSpace(ButtonText) && string.IsNullOrWhiteSpace(LinkUrl))
            yield return new ValidationResult("Link URL is required for a button.", new[] { nameof(LinkUrl) });

        var configuration = context.GetService(typeof(IConfiguration)) as IConfiguration;
        foreach (var (value, member, image) in new[] {
            (ImageUrl, nameof(ImageUrl), true), (MobileImageUrl, nameof(MobileImageUrl), true),
            (SecondaryImageUrl, nameof(SecondaryImageUrl), true), (LinkUrl, nameof(LinkUrl), false) })
        {
            if (!string.IsNullOrWhiteSpace(value) && !BannerUrlPolicy.IsAllowed(value, image, configuration))
                yield return new ValidationResult(image
                    ? "Use an uploaded image, a local asset, or an approved HTTPS image host."
                    : "Use an internal route or an approved HTTPS link host.", new[] { member });
        }
    }
}
