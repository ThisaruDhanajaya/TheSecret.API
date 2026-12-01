using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Implementations;
using TheSecret.API.DTOs.GiftBoxes;
namespace TheSecret.API.Controllers;
[ApiController, Route("api/gift-boxes")]
public class GiftBoxesController(GiftBoxService service) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> List() => Ok(await service.TemplatesAsync());
    [HttpGet("budgets")] public IActionResult Budgets() => Ok(GiftBoxService.Budgets);
    [Authorize(Roles = "Admin"), HttpGet("admin")] public async Task<IActionResult> AdminList() => Ok(await service.TemplatesAsync(true));
    [Authorize(Roles = "Admin"), HttpPost] public async Task<IActionResult> Create(CreateGiftBoxTemplateDto dto) => Ok(await service.SaveTemplateAsync(null, dto));
    [Authorize(Roles = "Admin"), HttpPut("{id:int}")] public async Task<IActionResult> Update(int id, CreateGiftBoxTemplateDto dto) => Ok(await service.SaveTemplateAsync(id, dto));
    [Authorize(Roles = "Admin"), HttpDelete("{id:int}")] public async Task<IActionResult> Delete(int id) { await service.DeactivateTemplateAsync(id); return NoContent(); }
}
