using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Products;

public sealed class ProductImageOrderRequest
{
    [Required]
    public int[] ImageIds { get; init; } = [];
}
