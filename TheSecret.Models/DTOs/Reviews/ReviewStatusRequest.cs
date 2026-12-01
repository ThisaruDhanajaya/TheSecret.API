
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Reviews;

public sealed class ReviewStatusRequest
{
    [Required]
    [RegularExpression("^(Approved|Rejected)$")]
    public string Status { get; init; } = "";
}
