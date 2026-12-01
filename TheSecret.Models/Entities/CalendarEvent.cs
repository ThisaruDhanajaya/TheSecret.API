
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class CalendarEvent
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = "";

    [MaxLength(2000)]
    public string? Description { get; set; }

    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }

    public bool IsAllDay { get; set; }

    // General, Order, Delivery, Vendor,
    // Meeting, Marketing, Holiday
    [Required, MaxLength(30)]
    public string Category { get; set; } = "General";

    // Scheduled, InProgress, Completed, Cancelled
    [Required, MaxLength(30)]
    public string Status { get; set; } = "Scheduled";

    [Required, MaxLength(7)]
    public string Color { get; set; } = "#FF702D";

    public int? OrderId { get; set; }
    public int? VendorId { get; set; }
    public int? BranchId { get; set; }

    public int CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
