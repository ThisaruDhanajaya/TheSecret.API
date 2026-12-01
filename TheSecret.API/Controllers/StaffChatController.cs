using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

namespace TheSecret.API.Controllers;

[ApiController, Route("api/staff-chat"), Authorize(Roles = "Admin,Vendor")]
public sealed class StaffChatController(ApplicationDbContext db) : ControllerBase
{
    private int CurrentId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    private IQueryable<User> ActiveStaff => db.Users.Where(u => u.IsActive && (u.Role == "Admin" || u.Role == "Vendor"));
    private Task<bool> IsActiveStaff() => ActiveStaff.AnyAsync(u => u.Id == CurrentId);

    [HttpGet("staff")]
    public async Task<IActionResult> Staff()
    {
        if (!await IsActiveStaff()) return Forbid();
        return Ok(await ActiveStaff.AsNoTracking().Where(u => u.Id != CurrentId).OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName, u.Role }).ToListAsync());
    }

    [HttpGet("messages/{staffId:int}")]
    public async Task<IActionResult> History(int staffId, [FromQuery, Range(0, int.MaxValue)] int afterId = 0)
    {
        if (!await IsActiveStaff()) return Forbid();
        if (staffId == CurrentId || !await ActiveStaff.AnyAsync(u => u.Id == staffId)) return NotFound();
        var userId = CurrentId;
        return Ok(await db.StaffMessages.AsNoTracking().Where(m => m.Id > afterId &&
            ((m.SenderId == userId && m.RecipientId == staffId) || (m.SenderId == staffId && m.RecipientId == userId)))
            .OrderBy(m => m.Id).Take(100).ToListAsync());
    }

    public sealed class SendRequest
    {
        [Required, StringLength(4000, MinimumLength = 1)]
        public string Message { get; set; } = "";
    }

    [HttpPost("messages/{staffId:int}")]
    public async Task<IActionResult> Send(int staffId, SendRequest request)
    {
        if (!await IsActiveStaff()) return Forbid();
        if (staffId == CurrentId || !await ActiveStaff.AnyAsync(u => u.Id == staffId)) return NotFound();
        if (string.IsNullOrWhiteSpace(request.Message)) return BadRequest(new { message = "Enter a message." });
        var saved = new StaffMessage { SenderId = CurrentId, RecipientId = staffId, Message = request.Message.Trim() };
        db.StaffMessages.Add(saved);
        await db.SaveChangesAsync();
        return Ok(saved);
    }
}
