
namespace TheSecret.Models.Entities;

public class CustomGiftBoxItem
{
    public int Id { get; set; }
    public int CustomGiftBoxId { get; set; }

    public int ProductId { get; set; }
    public int Quantity { get; set; }

    // Snapshot of price at selection
    public decimal UnitPrice { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public CustomGiftBox CustomGiftBox { get; set; } = null!;
    [System.Text.Json.Serialization.JsonIgnore]
    public Product Product { get; set; } = null!;
}

