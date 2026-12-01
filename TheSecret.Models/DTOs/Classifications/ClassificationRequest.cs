using System.ComponentModel.DataAnnotations;
namespace TheSecret.Models.DTOs.Classifications;

public class ClassificationRequest
{
    [Required, MaxLength(100)] public string Name { get; init; } = "";
    [Required, MaxLength(100), RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$")] public string Slug { get; init; } = "";
    [MaxLength(500)] public string? Description { get; init; }
    [Range(0, int.MaxValue)] public int DisplayOrder { get; init; }
    public bool IsActive { get; init; } = true;
}
public sealed class SubCategoryRequest : ClassificationRequest
{
    [Range(1, int.MaxValue)] public int CategoryId { get; init; }
}
public sealed class ProductTypeRequest : ClassificationRequest
{
    [Range(1, int.MaxValue)] public int SubCategoryId { get; init; }
}
