
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Deliveries;

public sealed class UpdateDeliveryStatusRequest
{
    [Required]
    [RegularExpression(
        "^(Pending|Assigned|PickedUp|OutForDelivery|Delivered|Failed|Cancelled)$")]
    public string Status { get; init; } = "";
}
