using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.API.DTOs.Returns;
using TheSecret.API.Services.Returns;
namespace TheSecret.API.Controllers;
[ApiController, Authorize(Roles = "Customer"), Route("api/product-returns")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProductReturnsController(ReturnManagementService service) : ControllerBase
{
    private string CustomerId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    [HttpGet] public async Task<IActionResult> List() => Ok(await service.GetCustomerAsync(CustomerId));
    [HttpGet("orders/{orderId:int}/eligibility")] public async Task<IActionResult> Eligibility(int orderId) => Ok(await service.EligibilityAsync(orderId, CustomerId));
    [HttpGet("{id:int}")] public async Task<IActionResult> Get(int id)
    {
        var item = await service.GetAsync(id);
        return item is null || item.CustomerId != CustomerId ? NotFound() : Ok(item);
    }
    [HttpPost] public async Task<IActionResult> Create(CreateReturnDto dto)
    {
        var item = await service.CreateAsync(dto, CustomerId);
        return CreatedAtAction(nameof(Get), new { id = item.Id }, item);
    }
    [HttpPut("{id:int}")] public async Task<IActionResult> Update(int id, UpdateReturnDetailsDto dto) => Ok(await service.UpdateAsync(id, dto, CustomerId));
    [HttpDelete("{id:int}")] public async Task<IActionResult> Cancel(int id) { await service.CancelAsync(id, CustomerId); return NoContent(); }
}


