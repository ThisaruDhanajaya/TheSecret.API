using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Branches;

public sealed class BranchProductRequest
{
    [Range(1, int.MaxValue)] public int BranchId { get; init; }
    [Range(0, int.MaxValue)] public int StockQuantity { get; init; }
    public bool IsAvailable { get; init; } = true;
    public bool AllowPickup { get; init; } = true;
    public bool AllowHomeDelivery { get; init; } = true;
    [Range(0, 2160)] public int PreparationHours { get; init; }
}

public sealed class UpdateBranchProductRequest
{
    [Range(0, int.MaxValue)] public int? StockQuantity { get; init; }
    public bool? IsAvailable { get; init; }
    public bool? AllowPickup { get; init; }
    public bool? AllowHomeDelivery { get; init; }
    [Range(0, 2160)] public int? PreparationHours { get; init; }
}
