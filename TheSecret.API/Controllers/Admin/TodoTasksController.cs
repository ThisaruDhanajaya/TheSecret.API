
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Tasks;
using TheSecret.Services.Interfaces;
using TheSecret.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace TheSecret.API.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/tasks")]
public sealed class TodoTasksController : ControllerBase
{
    [HttpGet("assignees")]
    public async Task<IActionResult> Assignees([FromServices] ApplicationDbContext db, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await db.Users.AsNoTracking()
            .Where(u => u.IsActive && (u.Role == "Admin" || u.Role == "Staff" || u.Role == "BranchManager"))
            .OrderBy(u => u.FullName).Select(u => new {u.Id, u.FullName, u.Role}).ToListAsync(ct));
    }
    private readonly ITodoTaskService _service;

    public TodoTasksController(ITodoTaskService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        [FromQuery] string? priority = null,
        [FromQuery] int? assignedToUserId = null)
    {
        var result = await _service.GetAllAsync(
            page, pageSize, search, status,
            priority, assignedToUserId);

        return Ok(result);
    }

    [HttpGet("stats")]
    public async Task<IActionResult> GetStats()
    {
        return Ok(await _service.GetStatsAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _service.GetByIdAsync(id);

        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] SaveTodoTaskRequest request)
    {
        if (!int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var adminId))
        {
            return Unauthorized();
        }

        try
        {
            var result = await _service.CreateAsync(
                request, adminId);

            return CreatedAtAction(
                nameof(GetById),
                new { id = result.Id },
                result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id, [FromBody] SaveTodoTaskRequest request)
    {
        try
        {
            return await _service.UpdateAsync(id, request)
                ? NoContent()
                : NotFound();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(
        int id,
        [FromBody] ChangeTaskStatusRequest request)
    {
        try
        {
            return await _service.ChangeStatusAsync(
                id, request.Status)
                ? NoContent()
                : NotFound();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        return await _service.DeleteAsync(id)
            ? NoContent()
            : NotFound();
    }
}
