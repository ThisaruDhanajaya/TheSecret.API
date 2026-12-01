using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Implementations;
using TheSecret.Models.DTOs.Classifications;
namespace TheSecret.API.Controllers;

[ApiController, Route("api/subcategories")]
public sealed class SubCategoriesController(ClassificationService service) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> List([FromQuery] int? categoryId) => Ok(await service.Subcategories(categoryId: categoryId));
    [HttpGet("{id:int}")] public async Task<IActionResult> Get(int id) {
        var item = (await service.Subcategories()).FirstOrDefault(s => s.Id == id); return item is null ? NotFound() : Ok(item);
    }
    [Authorize(Roles = "Admin"), HttpGet("/api/admin/subcategories")] public async Task<IActionResult> AdminList() => Ok(await service.Subcategories(all: true));
    [Authorize(Roles = "Admin"), HttpPost] public async Task<IActionResult> Create(SubCategoryRequest request) {
        var item = await service.SaveSubcategory(null, request); return Created($"/api/subcategories/{item!.Id}", item);
    }
    [Authorize(Roles = "Admin"), HttpPut("{id:int}")] public async Task<IActionResult> Update(int id, SubCategoryRequest request) {
        var item = await service.SaveSubcategory(id, request); return item is null ? NotFound() : Ok(item);
    }
    [Authorize(Roles = "Admin"), HttpDelete("{id:int}")] public async Task<IActionResult> Deactivate(int id) => await service.DeactivateSubcategory(id) ? NoContent() : NotFound();
}

[ApiController, Route("api/product-types")]
public sealed class ProductTypesController(ClassificationService service) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> List([FromQuery] int? subCategoryId) => Ok(await service.Types(subCategoryId: subCategoryId));
    [HttpGet("{id:int}")] public async Task<IActionResult> Get(int id) {
        var item = (await service.Types()).FirstOrDefault(t => t.Id == id); return item is null ? NotFound() : Ok(item);
    }
    [Authorize(Roles = "Admin"), HttpGet("/api/admin/product-types")] public async Task<IActionResult> AdminList() => Ok(await service.Types(all: true));
    [Authorize(Roles = "Admin"), HttpPost] public async Task<IActionResult> Create(ProductTypeRequest request) {
        var item = await service.SaveType(null, request); return Created($"/api/product-types/{item!.Id}", item);
    }
    [Authorize(Roles = "Admin"), HttpPut("{id:int}")] public async Task<IActionResult> Update(int id, ProductTypeRequest request) {
        var item = await service.SaveType(id, request); return item is null ? NotFound() : Ok(item);
    }
    [Authorize(Roles = "Admin"), HttpDelete("{id:int}")] public async Task<IActionResult> Deactivate(int id) => await service.DeactivateType(id) ? NoContent() : NotFound();
}
