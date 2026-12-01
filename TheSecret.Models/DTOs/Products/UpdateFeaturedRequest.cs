using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Products;

public sealed class UpdateFeaturedRequest
{
    public bool IsFeatured { get; set; }

    [Range(0, int.MaxValue)]
    public int FeaturedOrder { get; set; }
}
