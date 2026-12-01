using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Deliveries;

public sealed class BranchDeliveryRuleRequest : IValidatableObject
{
    [Required, RegularExpression("^(Standard|SameDay|Scheduled|Surprise)$")]
    public string ServiceType { get; init; } = "Standard";

    public bool IsEnabled { get; init; } = true;

    [Required, RegularExpression("^(Flat|Distance)$")]
    public string PricingMethod { get; init; } = "Flat";

    [Range(typeof(decimal), "0", "999999")]
    public decimal FlatFee { get; init; }

    [Range(typeof(decimal), "0", "999999")]
    public decimal BaseFee { get; init; }

    [Range(typeof(decimal), "0", "999999")]
    public decimal FeePerKm { get; init; }

    [Range(typeof(decimal), "0.1", "10000")]
    public decimal? MaximumDistanceKm { get; init; }

    [Range(0, 2160)]
    public int MinimumPreparationHours { get; init; }

    [Range(1, 127)]
    public int AvailableDays { get; init; } = 127;

    [Range(0, 1439)]
    public int WindowStartMinute { get; init; } = 540;

    [Range(1, 1440)]
    public int WindowEndMinute { get; init; } = 1080;

    [Range(1, 1440)]
    public int SlotMinutes { get; init; } = 60;

    public TimeOnly? SameDayCutoffTime { get; init; }

    [Range(1, 100000)]
    public int? MaxDailyOrders { get; init; }

    public List<BranchDeliveryZoneRequest>? Zones { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (WindowEndMinute <= WindowStartMinute)
            yield return new ValidationResult("WindowEndMinute must be strictly greater than WindowStartMinute.");
        if (SlotMinutes > (WindowEndMinute - WindowStartMinute))
            yield return new ValidationResult("SlotMinutes cannot exceed delivery window duration.");
    }
}
