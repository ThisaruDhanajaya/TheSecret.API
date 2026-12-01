
namespace TheSecret.Models.Entities;

public class ProductMedia
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string MediaType { get; set; } = "Image";
    public string Url { get; set; } = "";
    public string? ThumbnailUrl { get; set; }
    public string? AltText { get; set; }
    public string? Title { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class ProductVideo
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string VideoUrl { get; set; } = "";
    public string? ThumbnailUrl { get; set; }
    public string VideoType { get; set; } = "External";
    public int? DurationSeconds { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public class ProductContentSection
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string SectionType { get; set; } = "Text";
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string ContentJson { get; set; } = "{}";
    public string? ImageUrl { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public class ProductSpecification
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public string Value { get; set; } = "";
    public int SortOrder { get; set; }
}

public class BrandStory
{
    public int Id { get; set; }
    public int? BrandId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<BrandStorySlide> Slides { get; set; } = new();
}

public class BrandStorySlide
{
    public int Id { get; set; }
    public int BrandStoryId { get; set; }
    public string ImageUrl { get; set; } = "";
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? LinkUrl { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public BrandStory? BrandStory { get; set; }
}
