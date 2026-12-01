using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Wishlist;

public class AddWishlistRequest
{
    [Required]
    [Range(1, int.MaxValue,
        ErrorMessage = "Please select a valid product.")]
    public int ProductId { get; set; }
}