
namespace TheSecret.Models.Entities;

public class CartItem
{
    public int Id { get; set; }

    public int CartId { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public Cart Cart { get; set; } = null!;

    public int ProductId { get; set; }
    public int? ProductVariantId { get; set; }

    public int Quantity { get; set; }

    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}
