
using TheSecret.Models.DTOs.Permissions;

namespace TheSecret.Services.Interfaces;

public interface IPermissionService
{
    Task<List<RolePermissionsResponse>> GetAllRolesAsync(
        CancellationToken ct = default);

    Task<RolePermissionsResponse> GetRoleAsync(
        string role,
        CancellationToken ct = default);

    Task<RolePermissionsResponse> ReplaceAsync(
        string role,
        IEnumerable<string> permissions,
        int changedBy,
        CancellationToken ct = default);

    Task<bool> HasPermissionAsync(
        string role,
        string permission,
        CancellationToken ct = default);

    Task<List<PermissionAuditResponse>> GetAuditAsync(
        CancellationToken ct = default);
}
