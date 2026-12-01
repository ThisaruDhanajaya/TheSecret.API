namespace TheSecret.Models.Entities;
public class ProductVariantValue
{
    public int ProductVariantId { get; set; }
    public int ProductOptionValueId { get; set; }
    public ProductVariant Variant { get; set; } = null!;
    public ProductOptionValue OptionValue { get; set; } = null!;
}
