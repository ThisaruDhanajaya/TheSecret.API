
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Interfaces;
using TheSecret.Models.DTOs.Marketing;
using System.ComponentModel.DataAnnotations;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/marketing")]
public class MarketingController : ControllerBase
{
    private readonly IMarketingService _service;

    public MarketingController(IMarketingService service)
    {
        _service = service;
    }

    [HttpGet("banners")]
    [HttpGet("/api/banners")]
    public async Task<IActionResult> GetBanners([FromQuery, RegularExpression(BannerPositions.Pattern)] string? position = null)
    {
        return Ok(position is null ? await _service.GetActiveBannersAsync()
            : await _service.GetActiveBannersByPositionAsync(position));
    }
}
