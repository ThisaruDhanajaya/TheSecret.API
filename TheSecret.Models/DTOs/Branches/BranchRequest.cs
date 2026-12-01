using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Branches;

public sealed class BranchRequest
{
    [Required, MaxLength(100)] public string Name { get; init; } = "";
    [MaxLength(30), RegularExpression("^[A-Za-z0-9_-]*$")] public string Code { get; init; } = "";
    [MaxLength(100)] public string? District { get; init; }
    [Required, MaxLength(100)] public string City { get; init; } = "";
    [Required, MaxLength(200)] public string Address { get; init; } = "";
    [Phone, MaxLength(20)] public string? Phone { get; init; }
    public bool IsActive { get; init; } = true;
    public bool AllowPickup { get; init; } = true;
    public bool AllowDelivery { get; init; } = true;
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public TimeOnly? OpeningTime { get; init; }
    public TimeOnly? ClosingTime { get; init; }
}

public sealed class LegacyBranchBackfillRequest
{
    // An omitted list explicitly backfills all still-unconverted products.
    [MaxLength(1000)] public List<int>? ProductIds { get; init; }
}
