
namespace TheSecret.Models.Entities;

public class GiftBoxAllowedProduct
{
    public int Id { get; set; }
    public int GiftBoxTemplateId { get; set; }
    public int ProductId { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public GiftBoxTemplate GiftBoxTemplate { get; set; } = null!;
    [System.Text.Json.Serialization.JsonIgnore]
    public Product Product { get; set; } = null!;
}

