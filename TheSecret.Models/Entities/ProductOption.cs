
namespace TheSecret.Models.Entities;

public class ProductOption
{
    public int Id { get; set; }
    public int ProductId { get; set; }

    // Color, Size, Flavor, Weight
    public string Name { get; set; } = string.Empty;

    public bool IsRequired { get; set; } = true;
    public int DisplayOrder { get; set; }

    public ICollection<ProductOptionValue> Values { get; set; }
        = new List<ProductOptionValue>();
}
