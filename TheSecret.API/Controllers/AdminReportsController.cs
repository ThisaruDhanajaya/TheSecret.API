using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/reports")]
public sealed class AdminReportsController(IReportService service) : ControllerBase
{
    [HttpGet("sales")]
    public async Task<IActionResult> Sales([FromQuery, BindRequired] DateTimeOffset start,
        [FromQuery, BindRequired] DateTimeOffset end, CancellationToken cancellationToken)
    {
        if (start >= end) return BadRequest("Invalid date range.");
        return Ok(await service.GetSalesAsync(start.UtcDateTime, end.UtcDateTime, cancellationToken));
    }

    [HttpGet("products")]
    public async Task<IActionResult> Products([FromQuery, BindRequired] DateTimeOffset start,
        [FromQuery, BindRequired] DateTimeOffset end, CancellationToken cancellationToken)
    {
        if (start >= end) return BadRequest("Invalid date range.");
        return Ok(await service.GetProductSalesAsync(start.UtcDateTime, end.UtcDateTime, cancellationToken));
    }

    [HttpGet("payments")]
    public async Task<IActionResult> Payments([FromQuery, BindRequired] DateTimeOffset start,
        [FromQuery, BindRequired] DateTimeOffset end, CancellationToken cancellationToken)
    {
        if (start >= end) return BadRequest("Invalid date range.");
        return Ok(await service.GetPaymentsAsync(start.UtcDateTime, end.UtcDateTime, cancellationToken));
    }

    [HttpGet("deliveries")]
    public async Task<IActionResult> Deliveries([FromQuery, BindRequired] DateTimeOffset start,
        [FromQuery, BindRequired] DateTimeOffset end, CancellationToken cancellationToken)
    {
        if (start >= end) return BadRequest("Invalid date range.");
        return Ok(await service.GetDeliveriesAsync(start.UtcDateTime, end.UtcDateTime, cancellationToken));
    }
}
