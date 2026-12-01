namespace TheSecret.Models.DTOs.Products;

public sealed class ProductBadgeResponse
{
    public bool IsNew { get; set; }
    public bool IsBestSeller { get; set; }
    public bool IsFeatured { get; set; }
    public bool IsSoldOut { get; set; }
    public bool IsOnSale { get; set; }

    public int DiscountPercentage { get; set; }
}