
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Configuration;
using TheSecret.Models.DTOs.Permissions;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class PermissionService : IPermissionService
{
    private readonly ApplicationDbContext _db;

    public PermissionService(ApplicationDbContext db)
    {
        _db = db;
    }

    private static void ValidateRole(string role)
    {
        if (!PermissionCatalog.Roles.Contains(role))
            throw new ArgumentException("Invalid role.");
    }

    public async Task<List<RolePermissionsResponse>> GetAllRolesAsync(
        CancellationToken ct = default)
    {
        var rows = await _db.RolePermissions
            .AsNoTracking()
            .ToListAsync(ct);

        return PermissionCatalog.Roles
            .Select(role => new RolePermissionsResponse
            {
                RoleName = role,
                Permissions = role == "Admin"
                    ? PermissionCatalog.All.ToList()
                    : rows.Where(x => x.RoleName == role)
                        .Select(x => x.PermissionKey)
                        .OrderBy(x => x)
                        .ToList()
            })
            .ToList();
    }

    public async Task<RolePermissionsResponse> GetRoleAsync(
        string role,
        CancellationToken ct = default)
    {
        ValidateRole(role);

        if (role == "Admin")
        {
            return new RolePermissionsResponse
            {
                RoleName = role,
                Permissions = PermissionCatalog.All.ToList()
            };
        }

        var permissions = await _db.RolePermissions
            .AsNoTracking()
            .Where(x => x.RoleName == role)
            .OrderBy(x => x.PermissionKey)
            .Select(x => x.PermissionKey)
            .ToListAsync(ct);

        return new RolePermissionsResponse
        {
            RoleName = role,
            Permissions = permissions
        };
    }

    public async Task<bool> HasPermissionAsync(
        string role,
        string permission,
        CancellationToken ct = default)
    {
        if (!PermissionCatalog.IsValid(permission))
            return false;

        // Admin has full application permissions.
        if (role == "Admin")
            return true;

        if (!PermissionCatalog.Roles.Contains(role))
            return false;

        // Permission administration is reserved for Admin.
        if (permission.StartsWith("permissions.") ||
            permission.StartsWith("roles."))
            return false;

        return await _db.RolePermissions
            .AsNoTracking()
            .AnyAsync(x =>
                x.RoleName == role &&
                x.PermissionKey == permission, ct);
    }

    public async Task<RolePermissionsResponse> ReplaceAsync(
        string role,
        IEnumerable<string> permissions,
        int changedBy,
        CancellationToken ct = default)
    {
        ValidateRole(role);

        if (role == "Admin" || role == "Customer")
            throw new InvalidOperationException(
                "This role cannot be modified here.");

        var requested = permissions
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x)
            .ToArray();

        if (requested.Any(x =>
            !PermissionCatalog.IsValid(x)))
        {
            throw new ArgumentException(
                "Unknown permission supplied.");
        }

        if (requested.Any(x =>
            x.StartsWith("permissions.") ||
            x.StartsWith("roles.")))
        {
            throw new ArgumentException(
                "Role administration permissions are reserved.");
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(ct);

        var existing = await _db.RolePermissions
            .Where(x => x.RoleName == role)
            .ToListAsync(ct);

        var before = existing.Select(x => x.PermissionKey)
            .OrderBy(x => x).ToArray();

        _db.RolePermissions.RemoveRange(existing);

        foreach (var permission in requested)
        {
            _db.RolePermissions.Add(new RolePermission
            {
                RoleName = role,
                PermissionKey = permission
            });
        }

        var added = requested.Except(before).ToArray();
        var removed = before.Except(requested).ToArray();

        var details = System.Text.Json.JsonSerializer.Serialize(
            new { added, removed });

        _db.PermissionAuditLogs.Add(new PermissionAuditLog
        {
            RoleName = role,
            Action = "ReplacePermissions",
            Details = details,
            ChangedByUserId = changedBy
        });

        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await GetRoleAsync(role, ct);
    }

    public async Task<List<PermissionAuditResponse>> GetAuditAsync(
        CancellationToken ct = default)
    {
        return await _db.PermissionAuditLogs
            .AsNoTracking()
            .OrderByDescending(x => x.ChangedAt)
            .Take(100)
            .Select(x => new PermissionAuditResponse
            {
                Id = x.Id,
                RoleName = x.RoleName,
                Action = x.Action,
                Details = x.Details,
                ChangedByUserId = x.ChangedByUserId,
                ChangedAt = x.ChangedAt
            })
            .ToListAsync(ct);
    }
}
