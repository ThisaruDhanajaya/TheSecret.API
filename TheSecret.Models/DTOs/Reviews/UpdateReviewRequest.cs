using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Reviews;

public class UpdateReviewRequest
{
    [Range(1, 5)]
    public int Rating { get; init; }
    [Required, StringLength(2000)]
    public string Comment { get; init; } = string.Empty;
}
