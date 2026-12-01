using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace TheSecret.Models.Entities;

public sealed class BranchDeliveryRule
{
    public int Id { get; set; }

    public int BranchId { get; set; }
    [JsonIgnore]
    public Branch Branch { get; set; } = null!;

    [Required, MaxLength(30)]
    public string ServiceType { get; set; } = "Standard"; // Standard, SameDay, Scheduled, Surprise

    public bool IsEnabled { get; set; } = true;

    [Required, MaxLength(20)]
    public string PricingMethod { get; set; } = "Flat"; // Flat, Distance, Zone

    [Column(TypeName = "decimal(18,2)")]
    public decimal FlatFee { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal BaseFee { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal FeePerKm { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? MaximumDistanceKm { get; set; }

    public int MinimumPreparationHours { get; set; }

    // Bit 0 = Sunday, bit 6 = Saturday (127 = every day)
    public int AvailableDays { get; set; } = 127;

    public int WindowStartMinute { get; set; } = 540; // 09:00

    public int WindowEndMinute { get; set; } = 1080; // 18:00

    public int SlotMinutes { get; set; } = 60;

    public TimeOnly? SameDayCutoffTime { get; set; }

    public int? MaxDailyOrders { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<BranchDeliveryZone> Zones { get; set; } = [];
}
