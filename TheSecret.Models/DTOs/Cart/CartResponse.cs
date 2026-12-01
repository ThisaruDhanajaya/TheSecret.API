namespace TheSecret.Models.DTOs.Cart;

public sealed class CartResponse
{
    public int Id { get; init; }
    public int UserId { get; init; }
    public DateTime UpdatedAt { get; init; }
    public List<CartLineResponse> Items { get; init; } = [];
    public decimal Subtotal => Items.Sum(item => item.LineTotal);
    public int ItemCount => Items.Sum(item => item.Quantity);
}
public sealed class CartLineResponse
{
    public int Id { get; init; }
    public int CartId { get; init; }
    public int ProductId { get; init; }
    public int? ProductVariantId { get; init; }
    public string Name { get; init; } = "";
    public string? ImageUrl { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal RegularPrice { get; init; }
    public int Quantity { get; init; }
    public int StockQuantity { get; init; }
    public bool IsAvailable { get; init; }
    public decimal LineTotal => UnitPrice * Quantity;
}
