
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public sealed class RolePermission
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string RoleName { get; set; } = "";

    [Required, MaxLength(100)]
    public string PermissionKey { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
