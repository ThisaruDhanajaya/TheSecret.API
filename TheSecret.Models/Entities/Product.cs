namespace TheSecret.Models.Entities;

public sealed record Product
{
    public Product() { }

    public Product(int id, string name, string? description, decimal price, int stockQuantity)
    {
        Id = id; Name = name; Description = description; Price = price; StockQuantity = stockQuantity;
    }

    public int Id { get; set; }
    public int? SellerVendorId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public bool BranchInventoryEnabled { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public List<BranchProduct> BranchProducts { get; set; } = new();
    public int? CategoryId { get; set; }
    public int? SubCategoryId { get; set; }
    public int? ProductTypeId { get; set; }
    public string? SKU { get; set; }
    public bool HasVariants { get; set; }
    public bool IsCustomizable { get; set; }
    public bool IsActive { get; set; } = true;

    public bool IsPerishable { get; set; }
    public DateTime? ManufacturedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public List<ProductImage> Images { get; set; } = new();

    public bool IsDealOfWeek { get; set; } = false;

    public decimal? DealPrice { get; set; }

    public DateTime? DealStartDate { get; set; }

    public DateTime? DealEndDate { get; set; }

    public bool IsFeatured { get; set; } = false;

    public int FeaturedOrder { get; set; } = 0; 

    


}
