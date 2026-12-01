
namespace TheSecret.Models.DTOs.Calendar;

public sealed class CalendarEventResponse
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }

    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public bool IsAllDay { get; set; }

    public string Category { get; set; } = "";
    public string Status { get; set; } = "";
    public string Color { get; set; } = "";

    public int? OrderId { get; set; }
    public int? VendorId { get; set; }
    public int? BranchId { get; set; }

    public int CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
