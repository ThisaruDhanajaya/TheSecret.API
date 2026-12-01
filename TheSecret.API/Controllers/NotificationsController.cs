
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationService _service;

    public NotificationsController(INotificationService service)
    {
        _service = service;
    }

    private int? CurrentUserId()
    {
        var value = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        return int.TryParse(value, out var id)
            ? id : null;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var userId = CurrentUserId();
        if (userId == null) return Unauthorized();

        return Ok(await _service
            .GetMyNotificationsAsync(userId.Value));
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount()
    {
        var userId = CurrentUserId();
        if (userId == null) return Unauthorized();

        return Ok(new
        {
            count = await _service
                .GetUnreadCountAsync(userId.Value)
        });
    }

    [HttpPatch("{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id)
    {
        var userId = CurrentUserId();
        if (userId == null) return Unauthorized();

        var success = await _service
            .MarkAsReadAsync(id, userId.Value);

        return success ? NoContent() : NotFound();
    }

    [HttpPatch("read-all")]
    public async Task<IActionResult> MarkAllRead()
    {
        var userId = CurrentUserId();
        if (userId == null) return Unauthorized();

        var count = await _service
            .MarkAllAsReadAsync(userId.Value);

        return Ok(new { updatedCount = count });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = CurrentUserId();
        if (userId == null) return Unauthorized();

        var success = await _service
            .DeleteAsync(id, userId.Value);

        return success ? NoContent() : NotFound();
    }
}
