
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public sealed class TodoTask
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = "";

    [MaxLength(3000)]
    public string? Description { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = "New";

    [Required, MaxLength(20)]
    public string Priority { get; set; } = "Medium";

    public DateTime? StartAt { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    // Existing user / staff assignment
    public int? AssignedToUserId { get; set; }

    // Existing business records
    public int? OrderId { get; set; }
    public int? DeliveryId { get; set; }
    public int? VendorId { get; set; }
    public int? BranchId { get; set; }

    public int CreatedByUserId { get; set; }

    public bool IsDeleted { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
