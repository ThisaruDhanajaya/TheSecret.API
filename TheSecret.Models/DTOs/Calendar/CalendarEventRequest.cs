
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Calendar;

public sealed class CalendarEventRequest
{
    [Required, MaxLength(200)]
    public string Title { get; set; } = "";

    [MaxLength(2000)]
    public string? Description { get; set; }

    [Required]
    public DateTime StartAt { get; set; }

    [Required]
    public DateTime EndAt { get; set; }

    public bool IsAllDay { get; set; }

    [Required]
    public string Category { get; set; } = "General";

    [Required]
    public string Status { get; set; } = "Scheduled";

    [Required]
    public string Color { get; set; } = "#FF702D";

    public int? OrderId { get; set; }
    public int? VendorId { get; set; }
    public int? BranchId { get; set; }
}
