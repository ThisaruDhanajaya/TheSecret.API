using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController, Authorize, Route("api/deliveries")]
public sealed class DeliveriesController(IDeliveryService service) : ControllerBase
{
    [HttpGet("orders/{orderId:int}")]
    public async Task<IActionResult> Get(int orderId)
    {
        var delivery = await service.GetByOrderIdAsync(orderId, int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!));
        return delivery is null ? NotFound() : Ok(delivery);
    }
}

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/deliveries")]
public sealed class AdminDeliveriesController(IDeliveryService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List() => Ok(await service.GetAllAsync());

    [HttpGet("pending")]
    public async Task<IActionResult> Pending() => Ok(await service.GetPendingAsync());

    [HttpPost]
    public async Task<IActionResult> Create(CreateDeliveryRequest request) => StatusCode(201, await service.CreateAsync(request));

    [HttpPatch("{deliveryId:int}/assign")]
    public async Task<IActionResult> Assign(int deliveryId, AssignDeliveryRequest request) =>
        await service.AssignAsync(deliveryId, request) ? NoContent() : NotFound();

    [HttpPatch("{deliveryId:int}/status")]
    public async Task<IActionResult> Status(int deliveryId, UpdateDeliveryStatusRequest request) =>
        await service.UpdateStatusAsync(deliveryId, request.Status) ? NoContent() : NotFound();
}
