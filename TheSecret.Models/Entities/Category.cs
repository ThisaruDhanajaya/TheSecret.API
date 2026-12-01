
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class Category
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public List<Product> Products { get; set; } = new();

     // NEW: URL-friendly category name
    [Required, MaxLength(100)]
    public string Slug { get; set; } = string.Empty;

    // NEW: Category image
    public string? ImageUrl { get; set; }

    // NEW: Display order on website
    public int DisplayOrder { get; set; } = 0;

    // NEW: Automatically record creation time
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

}
