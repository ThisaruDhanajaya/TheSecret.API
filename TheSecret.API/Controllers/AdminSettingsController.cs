
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Settings;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/settings")]
public sealed class AdminSettingsController : ControllerBase
{
    private readonly IStoreSettingsService _service;

    public AdminSettingsController(IStoreSettingsService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var settings = await _service.GetAsync();

        return settings == null ? NotFound() : Ok(settings);
    }

    [HttpPut]
    public async Task<IActionResult> Update(
        [FromBody] UpdateStoreSettingsRequest request)
    {
        return Ok(await _service.UpdateAsync(request));
    }

    [HttpPatch("status")]
    public async Task<IActionResult> UpdateStatus(
        [FromBody] StoreStatusRequest request)
    {
        var success = await _service.UpdateStatusAsync(
            request.IsStoreOpen);

        return success ? NoContent() : NotFound();
    }
}
