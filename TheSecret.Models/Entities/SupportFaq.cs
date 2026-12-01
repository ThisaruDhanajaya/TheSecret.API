
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class SupportFaq
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Category { get; set; } = "General";

    [Required, MaxLength(500)]
    public string Question { get; set; } = "";

    [Required, MaxLength(4000)]
    public string Answer { get; set; } = "";

    public bool IsPublished { get; set; } = true;

    public int DisplayOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
