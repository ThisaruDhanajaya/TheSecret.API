
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.ProductVariants;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/admin/product-options")]
[Authorize(Roles = "Admin")]
public class ProductOptionsController : ControllerBase
{
    private readonly IProductVariantService _service;

    public ProductOptionsController(
        IProductVariantService service)
    {
        _service = service;
    }

    [HttpGet("product/{productId:int}")]
    public async Task<IActionResult> GetOptions(int productId)
    {
        return Ok(await _service.GetOptionsAsync(productId));
    }

    [HttpPost("product/{productId:int}")]
    public async Task<IActionResult> CreateOption(
        int productId,
        [FromBody] CreateProductOptionDto dto)
    {
        return Ok(await _service.CreateOptionAsync(
            productId, dto));
    }

    [HttpPut("{optionId:int}")]
    public async Task<IActionResult> UpdateOption(
        int optionId,
        [FromBody] UpdateProductOptionDto dto)
    {
        return Ok(await _service.UpdateOptionAsync(
            optionId, dto));
    }

    [HttpDelete("{optionId:int}")]
    public async Task<IActionResult> DeleteOption(int optionId)
    {
        await _service.DeleteOptionAsync(optionId);
        return NoContent();
    }

    [HttpPost("{optionId:int}/values")]
    public async Task<IActionResult> AddValue(
        int optionId,
        [FromBody] CreateProductOptionValueDto dto)
    {
        return Ok(await _service.AddOptionValueAsync(
            optionId, dto));
    }

    [HttpPut("values/{valueId:int}")]
    public async Task<IActionResult> UpdateValue(
        int valueId,
        [FromBody] UpdateProductOptionValueDto dto)
    {
        return Ok(await _service.UpdateOptionValueAsync(
            valueId, dto));
    }

    [HttpDelete("values/{valueId:int}")]
    public async Task<IActionResult> DeleteValue(int valueId)
    {
        await _service.DeleteOptionValueAsync(valueId);
        return NoContent();
    }
}
