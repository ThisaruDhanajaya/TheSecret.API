
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/store")]
public sealed class StoreController : ControllerBase
{
    private readonly IStoreSettingsService _service;

    public StoreController(IStoreSettingsService service)
    {
        _service = service;
    }

    [HttpGet("settings")]
    public async Task<IActionResult> GetPublicSettings()
    {
        var s = await _service.GetAsync();

        if (s == null)
            return NotFound();

        return Ok(new
        {
            s.StoreName,
            s.Description,
            s.City,
            s.Address,
            s.ContactPhone,
            s.ContactEmail,
            s.Currency,
            s.OpeningTime,
            s.ClosingTime,
            s.IsStoreOpen,
            s.IsDeliveryEnabled,
            s.IsPickupEnabled
        });
    }

    [HttpGet("delivery-info")]
    public async Task<IActionResult> GetDeliveryInfo()
    {
        var s = await _service.GetAsync();

        if (s == null)
            return NotFound();

        return Ok(new
        {
            s.City,
            s.DeliveryRadiusKm,
            s.BaseDeliveryFee,
            s.FeePerKm,
            s.IsDeliveryEnabled
        });
    }
}
