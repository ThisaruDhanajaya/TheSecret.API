namespace TheSecret.Models.DTOs.Wishlist;

public class WishlistResponse
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public string? SKU { get; set; }

    public string? Description { get; set; }

    public decimal Price { get; set; }

    public int StockQuantity { get; set; }

    public bool InStock => StockQuantity > 0;

    public string? ImageUrl { get; set; }

    public DateTime AddedAt { get; set; }
}