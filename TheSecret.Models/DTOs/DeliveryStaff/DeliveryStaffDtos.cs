using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.DeliveryStaff;

public sealed class SaveDeliveryStaffRequest
{
    [Required, StringLength(100)] public string FullName { get; set; } = "";
    [Required, Phone, StringLength(20)] public string Phone { get; set; } = "";
    [EmailAddress, StringLength(254)] public string? Email { get; set; }
    [StringLength(50)] public string? VehicleNumber { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed record DeliveryStaffResponse(int Id, string FullName, string Phone, string? Email,
    string? VehicleNumber, string? Notes, bool IsActive, string? PhotoUrl);
