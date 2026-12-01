namespace TheSecret.Models.DTOs.Deliveries;

public sealed record BranchDeliveryRuleResponse(
    int Id,
    int BranchId,
    string ServiceType,
    bool IsEnabled,
    string PricingMethod,
    decimal FlatFee,
    decimal BaseFee,
    decimal FeePerKm,
    decimal? MaximumDistanceKm,
    int MinimumPreparationHours,
    int AvailableDays,
    int WindowStartMinute,
    int WindowEndMinute,
    int SlotMinutes,
    TimeOnly? SameDayCutoffTime,
    int? MaxDailyOrders,
    bool IsDeleted,
    DateTime CreatedAt,
    List<BranchDeliveryZoneResponse> Zones
);

public sealed record BranchDeliveryZoneResponse(
    int Id,
    int BranchDeliveryRuleId,
    string District,
    string? Town,
    decimal Fee,
    decimal? MaximumDistanceKm,
    bool IsActive
);

public sealed class UpdateRuleStatusRequest
{
    public bool IsEnabled { get; init; }
}
