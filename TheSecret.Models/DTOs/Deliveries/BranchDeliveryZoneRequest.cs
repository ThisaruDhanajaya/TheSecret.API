using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Deliveries;

public sealed class BranchDeliveryZoneRequest
{
    [Required, MaxLength(100)]
    public string District { get; init; } = "";

    [MaxLength(100)]
    public string? Town { get; init; }

    [Range(typeof(decimal), "0", "999999")]
    public decimal Fee { get; init; }

    [Range(typeof(decimal), "0.1", "10000")]
    public decimal? MaximumDistanceKm { get; init; }

    public bool IsActive { get; init; } = true;
}
