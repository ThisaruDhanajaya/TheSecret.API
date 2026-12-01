using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.Configuration;
using TheSecret.Models.DTOs.Permissions;
using TheSecret.Services.Interfaces;
namespace TheSecret.API.Controllers.Admin;
[ApiController, Route("api/admin/permissions"), Authorize(Roles = "Admin")]
public sealed class PermissionsController(IPermissionService service) : ControllerBase
{
    [HttpGet] public IActionResult Catalog() => Ok(new { Roles = PermissionCatalog.Roles, Permissions = PermissionCatalog.All });
    [HttpGet("roles/{role}")] public async Task<IActionResult> Get(string role) => Ok(await service.GetRoleAsync(role));
    [HttpPut("roles/{role}")]
    public async Task<IActionResult> Replace(string role, UpdateRolePermissionsRequest request)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        try { return Ok(await service.ReplaceAsync(role, request.Permissions, userId)); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }
    [HttpGet("audit")] public async Task<IActionResult> Audit() => Ok(await service.GetAuditAsync());
}
