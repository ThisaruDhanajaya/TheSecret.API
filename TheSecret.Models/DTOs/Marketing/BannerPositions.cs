namespace TheSecret.Models.DTOs.Marketing;

public static class BannerPositions
{
    public const string Pattern = "^(Hero|PromoSmall|DealWeek|TopSelling|Trending|PromoHalf|Featured|Recommended|Seasonal)$";
    public static readonly IReadOnlyList<string> All = Array.AsReadOnly(new[]
    {
        "Hero", "PromoSmall", "DealWeek", "TopSelling", "Trending", "PromoHalf", "Featured", "Recommended", "Seasonal"
    });
}
