
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public sealed class PermissionAuditLog
{
    public long Id { get; set; }

    [Required, MaxLength(50)]
    public string RoleName { get; set; } = "";

    [Required, MaxLength(30)]
    public string Action { get; set; } = "";

    [Required, MaxLength(2000)]
    public string Details { get; set; } = "";

    public int ChangedByUserId { get; set; }

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}
