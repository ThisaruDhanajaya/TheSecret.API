
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TheSecret.Models.Entities;

public class ProductVariant
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal PriceAdjustment { get; set; }

    [MaxLength(100)] public string SKU { get; set; } = "";
    [MaxLength(500)] public string CombinationKey { get; set; } = "";
    public decimal Price { get; set; }
    public decimal? CompareAtPrice { get; set; }
    public int StockQuantity { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public List<ProductVariantValue> Values { get; set; } = new();
    public List<ProductVariantImage> Images { get; set; } = new();
    public bool IsActive { get; set; } = true;
}
