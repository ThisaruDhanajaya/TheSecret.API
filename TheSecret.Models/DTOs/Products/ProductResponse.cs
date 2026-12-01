namespace TheSecret.Models.DTOs.Products;

public sealed class ProductResponse
{
    public int Id { get; init; }
    public int? SellerVendorId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public decimal Price { get; init; }
    public int StockQuantity { get; init; }
    public bool BranchInventoryEnabled { get; init; }
    public int? CategoryId { get; init; }
    public int? SubCategoryId { get; init; }
    public int? ProductTypeId { get; init; }
    public string? SKU { get; init; }
    public bool HasVariants { get; init; }
    public bool IsCustomizable { get; init; }
    public bool IsActive { get; init; }
    public bool IsFeatured { get; init; }
    public int FeaturedOrder { get; init; }
    public bool IsPerishable { get; init; }
    public DateTime? ManufacturedAt { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
    public bool IsExpired { get; init; }
    public bool IsDealOfWeek { get; init; }
    public decimal? DealPrice { get; init; }
    public DateTime? DealStartDate { get; init; }
    public DateTime? DealEndDate { get; init; }
    public bool IsCurrentlyDeal { get; init; }
    public decimal EffectivePrice { get; init; }
    public decimal DiscountPercentage { get; init; }
    public long QuantitySold { get; set; }
    public List<ProductImageResponse> Images { get; init; } = new();
}
