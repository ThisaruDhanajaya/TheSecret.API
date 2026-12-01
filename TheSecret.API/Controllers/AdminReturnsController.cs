
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TheSecret.API.DTOs.Returns;
using TheSecret.API.Models.Returns;
using TheSecret.API.Services.Returns;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/admin/returns")]
[Authorize(Roles = "Admin")]
public class AdminReturnsController : ControllerBase
{
    private readonly ReturnManagementService _service;

    public AdminReturnsController(ReturnManagementService service)
    {
        _service = service;
    }

    private string AdminId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new UnauthorizedAccessException();

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] ReturnStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        return Ok(await _service.GetAllAsync(
            status, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetDetails(int id)
    {
        var result = await _service.GetAsync(id);
        return result == null ? NotFound() : Ok(result);
    }

    [HttpGet("{id:int}/context")]
    public async Task<IActionResult> GetContext(int id) => Ok(await _service.GetAdminContextAsync(id));

    [HttpPost("{id:int}/review")]
    public async Task<IActionResult> Review(
        int id,
        ReviewReturnDto dto)
    {
        return Ok(await _service.ReviewAsync(
            id, dto, AdminId));
    }

    [HttpPost("{id:int}/pickup")]
    public async Task<IActionResult> SchedulePickup(
        int id,
        ReturnPickupDto dto)
    {
        return Ok(await _service.SchedulePickupAsync(
            id, dto, AdminId));
    }

    [HttpPost("{id:int}/collected")]
    public async Task<IActionResult> Collected(int id)
    {
        return Ok(await _service.MarkCollectedAsync(
            id, AdminId));
    }

    [HttpPost("{id:int}/inspection")]
    public async Task<IActionResult> Inspect(
        int id,
        ReturnInspectionDto dto)
    {
        return Ok(await _service.InspectAsync(
            id, dto, AdminId));
    }

    [HttpPost("{id:int}/confirm-manual-refund")]
    public async Task<IActionResult> ConfirmRefund(
        int id,
        ReturnRefundDto dto)
    {
        return Ok(await _service.ConfirmManualRefundAsync(
            id, dto, AdminId));
    }

    [HttpPost("{id:int}/complete")]
    public async Task<IActionResult> Complete(int id)
    {
        return Ok(await _service.CompleteAsync(id, AdminId));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Archive(int id)
    {
        await _service.DeleteAsync(id, AdminId);
        return NoContent();
    }
}
