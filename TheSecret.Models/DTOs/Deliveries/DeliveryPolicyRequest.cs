using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Deliveries;

public sealed class DeliveryPolicyRequest : IValidatableObject
{
    public bool IsDeliveryAvailable { get; init; } = true;
    public bool StandardEnabled { get; init; } = true;
    public bool SameDayEnabled { get; init; }
    public bool ScheduledEnabled { get; init; } = true;
    public bool SurpriseEnabled { get; init; }
    [Range(0, 180)] public int? StandardMinDeliveryDays { get; init; }
    [Range(0, 180)] public int? StandardMaxDeliveryDays { get; init; }
    [Range(0, 2160)] public int MinimumPreparationHours { get; init; }
    [Range(0, 127)] public int AvailableDays { get; init; } = 127;
    [Range(0, 1439)] public int WindowStartMinute { get; init; }
    [Range(1, 1440)] public int WindowEndMinute { get; init; } = 1440;
    [Range(1, 1440)] public int SlotMinutes { get; init; } = 60;

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (StandardMinDeliveryDays.HasValue != StandardMaxDeliveryDays.HasValue
            || StandardMaxDeliveryDays < StandardMinDeliveryDays)
            yield return new ValidationResult("Enter both Standard delivery day limits, with the maximum at least the minimum.");
        if (WindowEndMinute <= WindowStartMinute || SlotMinutes > WindowEndMinute - WindowStartMinute)
            yield return new ValidationResult("The delivery window must contain at least one complete slot and cannot cross midnight.");
    }
}
