
namespace TheSecret.Models.Entities;

public class GiftBoxTemplate
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;
    public string BoxType { get; set; } = "Gift";
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }

    public decimal Budget { get; set; } = 10000m;
    public decimal SellingPrice { get; set; } = 10000m;

    public int MinItems { get; set; } = 1;
    public int MaxItems { get; set; } = 10;

    public bool IsActive { get; set; } = true;
    public bool AllowCustomization { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<GiftBoxAllowedProduct> AllowedProducts
        { get; set; } = new List<GiftBoxAllowedProduct>();
    public ICollection<GiftBoxDefaultItem> DefaultItems { get; set; } = new List<GiftBoxDefaultItem>();
}
