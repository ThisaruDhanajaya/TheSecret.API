namespace TheSecret.Models.DTOs.Products;

public sealed class RecommendedProductResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public decimal? DealPrice { get; set; }
    public string? ImageUrl { get; set; }
    public int? CategoryId { get; set; }
    public bool IsFeatured { get; set; }
}