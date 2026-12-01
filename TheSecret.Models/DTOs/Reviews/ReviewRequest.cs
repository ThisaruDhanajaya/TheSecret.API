using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Reviews;

public sealed class ReviewRequest
{
    [Range(1, int.MaxValue)]
    public int OrderId { get; init; }

    [Range(1, 5)]
    public int Rating { get; init; }

    [Required, MaxLength(1000)]
    public string Comment { get; init; } = string.Empty;
}
