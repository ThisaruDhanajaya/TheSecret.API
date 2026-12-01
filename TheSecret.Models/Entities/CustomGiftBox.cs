
namespace TheSecret.Models.Entities;

public class CustomGiftBox
{
    public int Id { get; set; }
    public int? OrderId { get; set; }
    public string? AdminNotes { get; set; }
    public int GiftBoxTemplateId { get; set; }

    public string CustomerId { get; set; } = string.Empty;

    public decimal Budget { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal SelectedTotal { get; set; }

    public string Status { get; set; } = "Draft";

    public string? GiftMessage { get; set; }
    public string? RecipientName { get; set; }
    public string? RecipientPhone { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<CustomGiftBoxItem> Items
        { get; set; } = new List<CustomGiftBoxItem>();
}
