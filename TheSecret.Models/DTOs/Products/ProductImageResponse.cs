
namespace TheSecret.Models.DTOs.Products;

public sealed class ProductImageResponse
{
    public int Id { get; init; }

    public int ProductId { get; init; }

    public string ImageUrl { get; init; } = "";

    public bool IsPrimary { get; init; }

    public int SortOrder { get; init; }
}
