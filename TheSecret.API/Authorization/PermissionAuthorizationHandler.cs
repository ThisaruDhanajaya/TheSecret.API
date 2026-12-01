using Microsoft.AspNetCore.Authorization;
using TheSecret.Services.Interfaces;
namespace TheSecret.API.Authorization;
public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;
public sealed class PermissionAuthorizationHandler(IPermissionService permissions) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true) return;
        foreach (var role in TheSecret.Models.Configuration.PermissionCatalog.Roles)
            if (context.User.IsInRole(role) && await permissions.HasPermissionAsync(role, requirement.Permission))
            { context.Succeed(requirement); return; }
    }
}
