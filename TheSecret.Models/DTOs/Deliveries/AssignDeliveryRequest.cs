
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Deliveries;

public sealed class AssignDeliveryRequest
{
    [Range(1, int.MaxValue)]
    public int? DeliveryStaffId { get; init; }

    [MaxLength(100)]
    public string RiderName { get; init; } = "";

    [MaxLength(20)]
    public string RiderPhone { get; init; } = "";

    [MaxLength(100)]
    public string? ExternalProvider { get; init; }

    [MaxLength(100)]
    public string? TrackingReference { get; init; }
}
