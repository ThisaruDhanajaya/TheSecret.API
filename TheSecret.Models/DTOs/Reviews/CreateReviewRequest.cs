using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Reviews;

public sealed class CreateReviewRequest : UpdateReviewRequest
{
    [Range(1, int.MaxValue)]
    public int OrderId { get; init; }
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }
}
