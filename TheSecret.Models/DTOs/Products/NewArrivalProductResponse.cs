namespace TheSecret.Models.DTOs.Products;

public sealed class NewArrivalProductResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }

    public decimal Price { get; set; }
    public decimal? DealPrice { get; set; }

    public int StockQuantity { get; set; }
    public int? CategoryId { get; set; }

    public string? ImageUrl { get; set; }

    public DateTime CreatedAt { get; set; }
}