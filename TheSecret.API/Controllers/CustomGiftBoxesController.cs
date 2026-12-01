using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Implementations;
using TheSecret.API.DTOs.GiftBoxes;
namespace TheSecret.API.Controllers;
[ApiController, Authorize(Roles = "Customer"), Route("api/custom-gift-boxes")]
public class CustomGiftBoxesController(GiftBoxService service) : ControllerBase
{
    private string CustomerId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    [HttpGet] public async Task<IActionResult> List() => Ok(await service.MineAsync(CustomerId));
    [HttpPost] public async Task<IActionResult> Create(SaveCustomGiftBoxDto dto) => Ok(await service.SaveAsync(CustomerId, null, dto));
    [HttpPut("{id:int}")] public async Task<IActionResult> Update(int id, SaveCustomGiftBoxDto dto) => Ok(await service.SaveAsync(CustomerId, id, dto));
    [HttpPost("{id:int}/submit")] public async Task<IActionResult> Submit(int id) => Ok(await service.SubmitAsync(CustomerId,id));
    [HttpDelete("{id:int}")] public async Task<IActionResult> Delete(int id) { await service.DeleteAsync(CustomerId, id); return NoContent(); }
}

[ApiController,Authorize(Roles="Admin"),Route("api/admin/custom-gift-boxes")]
public class AdminCustomGiftBoxesController(GiftBoxService service,TheSecret.Data.Context.ApplicationDbContext db) : ControllerBase
{
    [HttpPost] public async Task<IActionResult> Create([FromQuery] int customerId, SaveCustomGiftBoxDto dto)
    {
        if(!await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(db.Users,x=>x.Id==customerId && x.Role=="Customer" && x.IsActive)) return BadRequest("Choose an active customer.");
        var box=await service.SaveAsync(customerId.ToString(),null,dto);
        return Ok(await service.SubmitAsync(customerId.ToString(),box.Id));
    }
    [HttpGet] public async Task<IActionResult> List() => Ok(await service.AllAsync());
    [HttpPost("{id:int}/review")] public async Task<IActionResult> Review(int id,TheSecret.Models.DTOs.Cakes.ReviewGiftBoxDto dto) => Ok(await service.ReviewAsync(id,dto));
}
