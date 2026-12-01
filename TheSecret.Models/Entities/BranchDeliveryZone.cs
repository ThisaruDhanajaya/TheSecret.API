using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace TheSecret.Models.Entities;

public sealed class BranchDeliveryZone
{
    public int Id { get; set; }

    public int BranchDeliveryRuleId { get; set; }
    [JsonIgnore]
    public BranchDeliveryRule BranchDeliveryRule { get; set; } = null!;

    [Required, MaxLength(100)]
    public string District { get; set; } = "";

    [MaxLength(100)]
    public string? Town { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Fee { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? MaximumDistanceKm { get; set; }

    public bool IsActive { get; set; } = true;
}
