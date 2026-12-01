
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Permissions;

public sealed class UpdateRolePermissionsRequest
{
    [Required]
    public List<string> Permissions { get; set; } = new();
}

public sealed class RolePermissionsResponse
{
    public string RoleName { get; set; } = "";
    public List<string> Permissions { get; set; } = new();
}

public sealed class PermissionAuditResponse
{
    public long Id { get; set; }
    public string RoleName { get; set; } = "";
    public string Action { get; set; } = "";
    public string Details { get; set; } = "";
    public int ChangedByUserId { get; set; }
    public DateTime ChangedAt { get; set; }
}
