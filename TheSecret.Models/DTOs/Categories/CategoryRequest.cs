
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Categories;

public sealed class CategoryRequest
{
    [Required, MaxLength(100)]
    public string Name { get; init; } = "";

    [MaxLength(500)]
    public string? Description { get; init; }

    [Required, MaxLength(100)]
    public string Slug { get; init; } = "";

    public string? ImageUrl { get; init; }

    [Range(0, int.MaxValue)]
    public int DisplayOrder { get; init; }
}
