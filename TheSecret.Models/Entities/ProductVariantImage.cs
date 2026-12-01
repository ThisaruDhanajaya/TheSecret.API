
namespace TheSecret.Models.Entities;

public class ProductVariantImage
{
    public int Id { get; set; }

    public int ProductVariantId { get; set; }

    public string ImageUrl { get; set; } = string.Empty;

    public bool IsPrimary { get; set; }

    public int DisplayOrder { get; set; }

    public ProductVariant Variant { get; set; } = null!;
}
