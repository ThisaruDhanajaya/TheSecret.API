using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Implementations;
using TheSecret.Models.DTOs.Cakes;
namespace TheSecret.API.Controllers;
[ApiController, Authorize(Roles = "Customer"), Route("api/cake-requests")]
public class CakeRequestsController(CakeRequestService service) : ControllerBase
{
    private int CustomerId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException());
    [HttpGet] public async Task<IActionResult> List() => Ok(await service.ListAsync(CustomerId));
    [HttpGet("{id:int}")] public async Task<IActionResult> Get(int id) => Ok(await service.GetAsync(id, CustomerId));
    [HttpPost] public async Task<IActionResult> Create(CreateCakeRequestDto dto) { var item = await service.CreateAsync(CustomerId, dto); return CreatedAtAction(nameof(Get), new { id = item.Id }, item); }
    [HttpPost("{id:int}/accept")] public async Task<IActionResult> Accept(int id) => Ok(await service.DecideAsync(id, CustomerId, true));
    [HttpPost("{id:int}/decline")] public async Task<IActionResult> Decline(int id) => Ok(await service.DecideAsync(id, CustomerId, false));
    [HttpDelete("{id:int}")] public async Task<IActionResult> Cancel(int id) { await service.CancelAsync(id, CustomerId); return NoContent(); }
}
[ApiController, Authorize(Roles = "Admin"), Route("api/admin/cake-requests")]
public class AdminCakeRequestsController(CakeRequestService service, TheSecret.Data.Context.ApplicationDbContext db) : ControllerBase
{
    [HttpPost] public async Task<IActionResult> Create([FromQuery] int customerId, CreateCakeRequestDto dto)
    {
        if(!await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(db.Users,x=>x.Id==customerId && x.Role=="Customer" && x.IsActive)) return BadRequest("Choose an active customer.");
        return Ok(await service.CreateAsync(customerId,dto));
    }
    [HttpGet] public async Task<IActionResult> List() => Ok(await service.ListAsync());
    [HttpGet("{id:int}")] public async Task<IActionResult> Get(int id) => Ok(await service.GetAsync(id));
    [HttpPost("{id:int}/review")] public async Task<IActionResult> Review(int id, ReviewCakeRequestDto dto) =>
        Ok(await service.ReviewAsync(id, int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException()), dto));
}

[ApiController, Route("api/cake-designs")]
public class CakeDesignsController(CakeRequestService service) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> List() => Ok(await service.DesignsAsync());
    [Authorize(Roles="Admin"),HttpGet("admin")] public async Task<IActionResult> AdminList() => Ok(await service.DesignsAsync(true));
    [Authorize(Roles="Admin"),HttpPost] public async Task<IActionResult> Create(SaveCakeDesignDto dto) => Ok(await service.SaveDesignAsync(null,dto));
    [Authorize(Roles="Admin"),HttpPut("{id:int}")] public async Task<IActionResult> Update(int id,SaveCakeDesignDto dto) => Ok(await service.SaveDesignAsync(id,dto));
    [Authorize(Roles="Admin"),HttpDelete("{id:int}")] public async Task<IActionResult> Delete(int id) {await service.DeactivateDesignAsync(id);return NoContent();}
}

[ApiController,Authorize(Roles="Customer")]
public class CustomOrderCheckoutController(CustomOrderCheckoutService service) : ControllerBase
{
    private int CustomerId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException());
    [HttpPost("api/cake-requests/{id:int}/checkout")] public async Task<IActionResult> Cake(int id,CustomOrderCheckoutDto dto) => Ok(await service.CheckoutAsync(CustomerId,id,true,dto));
    [HttpPost("api/custom-gift-boxes/{id:int}/checkout")] public async Task<IActionResult> Gift(int id,CustomOrderCheckoutDto dto) => Ok(await service.CheckoutAsync(CustomerId,id,false,dto));
}
