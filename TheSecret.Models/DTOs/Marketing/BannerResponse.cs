
namespace TheSecret.Models.DTOs.Marketing;

public sealed class BannerResponse
{
    public int Id { get; init; }
    public string Title { get; init; } = "";
    public string? Subtitle { get; init; }
    public string ImageUrl { get; init; } = "";
    public string? MobileImageUrl { get; init; }
    public string? SecondaryImageUrl { get; init; }
    public string Position { get; init; } = "Hero";
    public string? EyebrowText { get; init; }
    public string? PriceText { get; init; }
    public string BackgroundColor { get; init; } = "#FCEEF2";
    public string TextColor { get; init; } = "#171A3B";
    public string? LinkUrl { get; init; }
    public string? ButtonText { get; init; }
    public int DisplayOrder { get; init; }
    public bool IsFullImage { get; init; }
    public bool IsActive { get; init; }
    public bool IsCurrentlyVisible { get; init; }
    public DateTime StartsAt { get; init; }
    public DateTime ExpiresAt { get; init; }
}
