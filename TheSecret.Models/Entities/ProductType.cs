using System.ComponentModel.DataAnnotations;
namespace TheSecret.Models.Entities;

public sealed class ProductType
{
    public int Id { get; set; }
    public int SubCategoryId { get; set; }
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    [Required, MaxLength(100)] public string Slug { get; set; } = "";
    [MaxLength(500)] public string? Description { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
