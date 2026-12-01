namespace TheSecret.Models.Entities;

// Exactly one classification owns a policy. Missing rows inherit from the parent.
public sealed class DeliveryPolicy
{
    public int Id { get; set; }
    public int? CategoryId { get; set; }
    public int? SubCategoryId { get; set; }
    public int? ProductTypeId { get; set; }
    public bool IsDeliveryAvailable { get; set; } = true;
    public bool StandardEnabled { get; set; } = true;
    public bool SameDayEnabled { get; set; }
    public bool ScheduledEnabled { get; set; } = true;
    public bool SurpriseEnabled { get; set; }
    public int? StandardMinDeliveryDays { get; set; }
    public int? StandardMaxDeliveryDays { get; set; }
    public int MinimumPreparationHours { get; set; }
    // Bit 0 = Sunday, bit 6 = Saturday; local minutes since midnight.
    public int AvailableDays { get; set; } = 127;
    public int WindowStartMinute { get; set; }
    public int WindowEndMinute { get; set; } = 1440;
    public int SlotMinutes { get; set; } = 60;
}
