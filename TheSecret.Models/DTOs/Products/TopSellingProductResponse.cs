namespace TheSecret.Models.DTOs.Products;

public sealed class TopSellingProductResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public decimal? DealPrice { get; set; }
    public int StockQuantity { get; set; }
    public int TotalSold { get; set; }
}