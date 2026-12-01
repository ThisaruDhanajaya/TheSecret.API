
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs;

public class MediaRequest
{
    [Required]
    public string MediaType { get; set; } = "Image";

    [Required, Url]
    public string Url { get; set; } = "";

    public string? ThumbnailUrl { get; set; }
    public string? AltText { get; set; }
    public string? Title { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

public class VideoRequest
{
    [Required, MaxLength(200)]
    public string Title { get; set; } = "";

    public string? Description { get; set; }

    [Required, RegularExpression(@"^(https://\S+|/uploads/product-videos/[a-f0-9]{32}\.(mp4|webm))$")]
    public string VideoUrl { get; set; } = "";

    public string? ThumbnailUrl { get; set; }
    public string VideoType { get; set; } = "External";
    public int? DurationSeconds { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ContentSectionRequest
{
    [Required]
    public string SectionType { get; set; } = "Text";

    public string? Title { get; set; }
    public string? Description { get; set; }
    public string ContentJson { get; set; } = "{}";
    public string? ImageUrl { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class SpecificationRequest
{
    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    [Required, MaxLength(1000)]
    public string Value { get; set; } = "";

    public int SortOrder { get; set; }
}

public class BrandStoryRequest
{
    public int? BrandId { get; set; }

    [Required, MaxLength(250)]
    public string Title { get; set; } = "";

    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class BrandStorySlideRequest
{
    [Required, Url]
    public string ImageUrl { get; set; } = "";

    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? LinkUrl { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
