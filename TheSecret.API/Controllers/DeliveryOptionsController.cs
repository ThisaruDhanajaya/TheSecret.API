using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController, Authorize, Route("api/deliveries/options")]
public sealed class DeliveryOptionsController(IDeliveryOptionsService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] int? productId, [FromQuery] DateOnly? date, [FromQuery] int? branchId = null) => Ok(
        await service.GetOptionsAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), productId, date, branchId));
}

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/delivery-settings/{scope}/{id:int}")]
public sealed class AdminDeliverySettingsController(IDeliveryOptionsService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(string scope, int id) => Ok(await service.GetPolicyAsync(scope, id));

    [HttpPut]
    public async Task<IActionResult> Put(string scope, int id, DeliveryPolicyRequest request) =>
        Ok(await service.SavePolicyAsync(scope, id, request));

    [HttpDelete]
    public async Task<IActionResult> Delete(string scope, int id)
    {
        await service.DeletePolicyAsync(scope, id);
        return NoContent();
    }
}
