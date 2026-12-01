
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TheSecret.Models.Entities;

public class Delivery
{
    public int Id { get; set; }

    public int OrderId { get; set; }
    public int? DeliveryStaffId { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public Order Order { get; set; } = null!;

    [Required, MaxLength(20)]
    public string DeliveryMethod { get; set; } = "Own";

    [Required, MaxLength(30)]
    public string Status { get; set; } = "Pending";

    [MaxLength(100)]
    public string? RiderName { get; set; }

    [MaxLength(20)]
    public string? RiderPhone { get; set; }

    [MaxLength(100)]
    public string? ExternalProvider { get; set; }

    [MaxLength(100)]
    public string? TrackingReference { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal DeliveryFee { get; set; }

    public DateTime? ScheduledAt { get; set; }
    public DateTime? PickedUpAt { get; set; }
    public DateTime? DeliveredAt { get; set; }

    public DateTime CreatedAt { get; set; } =
        DateTime.UtcNow;
}
