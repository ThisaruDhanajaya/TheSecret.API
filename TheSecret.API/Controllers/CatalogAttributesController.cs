using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

namespace TheSecret.API.Controllers;

[ApiController]
public class CatalogAttributesController(CatalogAttributeService service) : ControllerBase
{
    [HttpGet("api/admin/catalog-attributes"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Definitions() => Ok(await service.DefinitionsAsync());
    [HttpPost("api/admin/catalog-attributes"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CatalogAttribute input) => Ok(await service.SaveAsync(null, input));
    [HttpPut("api/admin/catalog-attributes/{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, CatalogAttribute input) => Ok(await service.SaveAsync(id, input));
    [HttpGet("api/admin/products/{id:int}/attributes"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Values(int id) => Ok(await service.ProductValuesAsync(id));
    [HttpPut("api/admin/products/{id:int}/attributes"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> SaveValues(int id, List<ProductAttributeValue> input) { await service.SaveProductValuesAsync(id, input); return NoContent(); }
    [HttpGet("api/catalog-filters"), AllowAnonymous]
    public async Task<IActionResult> Filters() => Ok(await service.FacetsAsync());
}
