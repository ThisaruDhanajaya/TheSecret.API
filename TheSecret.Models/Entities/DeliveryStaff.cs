using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace TheSecret.Models.Entities;

public sealed class DeliveryStaff
{
    public int Id { get; set; }
    [MaxLength(100)] public string FullName { get; set; } = "";
    [MaxLength(20)] public string Phone { get; set; } = "";
    [MaxLength(254)] public string? Email { get; set; }
    [MaxLength(50)] public string? VehicleNumber { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    [JsonIgnore, MaxLength(100)] public string? PhotoPath { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
