
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class MarketingBanner
{
    public int Id { get; set; }

    public bool IsFullImage { get; set; }

    [Required, MaxLength(150)]
    public string Title { get; set; } = "";

    [MaxLength(500)]
    public string? Subtitle { get; set; }

    [Required, MaxLength(1000)]
    public string ImageUrl { get; set; } = "";

    [MaxLength(1000)]
    public string? MobileImageUrl { get; set; }

    [MaxLength(1000)]
    public string? SecondaryImageUrl { get; set; }

    [Required, MaxLength(30)]
    public string Position { get; set; } = "Hero";

    [MaxLength(100)]
    public string? EyebrowText { get; set; }

    [MaxLength(100)]
    public string? PriceText { get; set; }

    [Required, MaxLength(7)]
    public string BackgroundColor { get; set; } = "#FCEEF2";

    [Required, MaxLength(7)]
    public string TextColor { get; set; } = "#171A3B";

    [MaxLength(500)]
    public string? LinkUrl { get; set; }

    [MaxLength(50)]
    public string? ButtonText { get; set; }

    public int DisplayOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime StartsAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; } =
        DateTime.UtcNow;
}
