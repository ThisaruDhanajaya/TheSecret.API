
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Cart;

public sealed class UpdateCartItemRequest
{
    [Range(1, 100)]
    public int Quantity { get; init; }
}
