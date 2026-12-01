
namespace TheSecret.Models.Entities;

public class ProductOptionValue
{
    public int Id { get; set; }

    public int ProductOptionId { get; set; }

    // Red, Blue, Small, Medium
    public string Value { get; set; } = string.Empty;

    // Optional: #FF0000
    public string? ColorHex { get; set; }

    // Optional preview image
    public string? ImageUrl { get; set; }

    public int DisplayOrder { get; set; }

    public ProductOption ProductOption { get; set; } = null!;
}
