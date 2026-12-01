
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Marketing;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/marketing/banners")]
[Route("api/admin/banners")]
public class AdminMarketingController : ControllerBase
{
    private readonly IMarketingService _service;

    public AdminMarketingController(IMarketingService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        return Ok(await _service.GetAllBannersAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var banner = await _service.GetBannerByIdAsync(id);

        return banner == null ? NotFound() : Ok(banner);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] BannerRequest request)
    {
        var banner = await _service.CreateBannerAsync(request);

        return CreatedAtAction(
            nameof(GetById),
            new { id = banner.Id },
            banner);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id, [FromBody] BannerRequest request)
    {
        var banner = await _service.UpdateBannerAsync(id, request);

        return banner == null ? NotFound() : Ok(banner);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        // Keep the original route's deactivation behavior for existing clients.
        var legacyRoute = Request.Path.StartsWithSegments("/api/admin/marketing");
        var success = legacyRoute ? await _service.DeactivateBannerAsync(id)
            : await _service.DeleteBannerAsync(id);

        return success ? NoContent() : NotFound();
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, [FromBody] BannerStatusRequest request)
    {
        var success = await _service.SetBannerStatusAsync(id, request.IsActive!.Value);
        return success ? NoContent() : NotFound();
    }
}
