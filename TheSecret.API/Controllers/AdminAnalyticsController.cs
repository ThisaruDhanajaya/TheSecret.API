
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/admin/analytics")]
[Authorize(Roles = "Admin")]
public sealed class AdminAnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _service;

    public AdminAnalyticsController(IAnalyticsService service)
    {
        _service = service;
    }

    [HttpGet("revenue")]
    public async Task<IActionResult> Revenue(
        [FromQuery] DateTimeOffset start,
        [FromQuery] DateTimeOffset end)
    {
        if (start >= end)
            return BadRequest("Invalid date range.");

        var result = await _service.GetRevenueAsync(
            start.UtcDateTime, end.UtcDateTime);

        return Ok(result);
    }

    [HttpGet("categories")]
    public async Task<IActionResult> Categories(
        [FromQuery] DateTimeOffset start,
        [FromQuery] DateTimeOffset end)
    {
        if (start >= end)
            return BadRequest("Invalid date range.");

        return Ok(await _service.GetCategorySalesAsync(
            start.UtcDateTime, end.UtcDateTime));
    }

    [HttpGet("top-products")]
    public async Task<IActionResult> TopProducts(
        [FromQuery] DateTimeOffset start,
        [FromQuery] DateTimeOffset end)
    {
        if (start >= end)
            return BadRequest("Invalid date range.");

        return Ok(await _service.GetTopProductsAsync(
            start.UtcDateTime, end.UtcDateTime));
    }

    [HttpGet("orders")]
    public async Task<IActionResult> Orders(
        [FromQuery] DateTimeOffset start,
        [FromQuery] DateTimeOffset end)
    {
        if (start >= end)
            return BadRequest("Invalid date range.");

        return Ok(await _service.GetOrderStatisticsAsync(
            start.UtcDateTime, end.UtcDateTime));
    }
}
