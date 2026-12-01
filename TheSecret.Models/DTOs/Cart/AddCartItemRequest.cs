
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Cart;

public sealed class AddCartItemRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }
    [Range(1, int.MaxValue)]
    public int? ProductVariantId { get; init; }

    [Range(1, 100)]
    public int Quantity { get; init; } = 1;
}
