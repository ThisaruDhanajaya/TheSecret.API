
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Deliveries;

public sealed class CreateDeliveryRequest
{
    [Range(1, int.MaxValue)]
    public int OrderId { get; init; }

    [Required]
    [RegularExpression("^(Own|Outsourced|External)$")]
    public string DeliveryMethod { get; init; } = "Own";

    public DateTime? ScheduledAt { get; init; }
}
