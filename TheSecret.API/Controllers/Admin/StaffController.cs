using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

namespace TheSecret.API.Controllers.Admin;

[ApiController, Route("api/admin/staff"), Authorize(Roles = "Admin")]
public sealed class StaffController(ApplicationDbContext db, IPasswordHasher<User> hasher) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await db.Users.AsNoTracking().Where(u => u.Role == "Staff" || u.Role == "Admin" || u.Role == "BranchManager")
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName, u.Email, u.PhoneNumber, u.Role, u.IsActive }).ToListAsync(ct));
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateStaffRequest request, CancellationToken ct)
    {
        var normalized = request.Email.Trim().ToUpperInvariant();
        if (await db.Users.AnyAsync(u => EF.Property<string>(u, "NormalizedEmail") == normalized, ct))
            return Conflict(new { message = "An account with this email already exists." });
        var user = new User {
            FullName = request.FullName.Trim(), Email = request.Email.Trim(),
            PhoneNumber = request.PhoneNumber?.Trim(), Role = request.Role
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        { return Conflict(new { message = "An account with this email already exists." }); }
        Response.Headers.CacheControl = "no-store";
        return StatusCode(201, new { user.Id, user.FullName, user.Email, user.PhoneNumber, user.Role, user.IsActive });
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> Status(int id, StaffStatusRequest request, CancellationToken ct)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString())
            return BadRequest(new { message = "You cannot deactivate your own account." });
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct)
            : await db.Database.BeginTransactionAsync(ct);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id && (u.Role == "Staff" || u.Role == "Admin" || u.Role == "BranchManager"), ct);
        if (user is null) return NotFound();
        if (!request.IsActive!.Value && user.Role == "Admin" && user.IsActive &&
            await db.Users.CountAsync(u => u.Role == "Admin" && u.IsActive, ct) <= 1)
            return Conflict(new { message = "Keep at least one active administrator." });
        user.IsActive = request.IsActive!.Value;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [HttpPatch("{id:int}/role")]
    public async Task<IActionResult> Role(int id, TeamRoleRequest request, CancellationToken ct)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString())
            return BadRequest(new { message = "You cannot change your own account role." });
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct)
            : await db.Database.BeginTransactionAsync(ct);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id && (u.Role == "Staff" || u.Role == "Admin" || u.Role == "BranchManager"), ct);
        if (user is null) return NotFound();
        if (user.Role == "Admin" && user.IsActive && request.Role != "Admin" &&
            await db.Users.CountAsync(u => u.Role == "Admin" && u.IsActive, ct) <= 1)
            return Conflict(new { message = "Keep at least one active administrator." });
        user.Role = request.Role;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }
}

public sealed class CreateStaffRequest
{
    [Required, StringLength(100)] public string FullName { get; init; } = "";
    [Required, EmailAddress, StringLength(254)] public string Email { get; init; } = "";
    [Phone, StringLength(20)] public string? PhoneNumber { get; init; }
    [Required, StringLength(128, MinimumLength = 12)] public string Password { get; init; } = "";
    [Required, RegularExpression("^(Admin|Staff|BranchManager)$")] public string Role { get; init; } = "Staff";
}

public sealed class TeamRoleRequest
{
    [Required, RegularExpression("^(Admin|Staff|BranchManager)$")] public string Role { get; init; } = "";
}

public sealed class StaffStatusRequest
{
    [Required] public bool? IsActive { get; init; }
}
