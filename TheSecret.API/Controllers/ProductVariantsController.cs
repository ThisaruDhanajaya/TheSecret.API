
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.ProductVariants;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/product-variants")]
public class ProductVariantsController : ControllerBase
{
    private readonly IProductVariantService _service;

    public ProductVariantsController(
        IProductVariantService service)
    {
        _service = service;
    }

    // Public customer endpoint
    [HttpGet("product/{productId:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetProductVariants(
        int productId)
    {
        var variants = await _service.GetVariantsAsync(
            productId, activeOnly: true);

        return Ok(variants);
    }

    // Admin: all variants, including inactive
    [HttpGet("admin/product/{productId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAdminVariants(
        int productId)
    {
        return Ok(await _service.GetVariantsAsync(
            productId));
    }

    [HttpPost("product/{productId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateVariant(
        int productId,
        [FromBody] CreateProductVariantDto dto)
    {
        return Ok(await _service.CreateVariantAsync(
            productId, dto));
    }

    [HttpPut("{variantId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateVariant(
        int variantId,
        [FromBody] UpdateProductVariantDto dto)
    {
        return Ok(await _service.UpdateVariantAsync(
            variantId, dto));
    }

    [HttpDelete("{variantId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteVariant(int variantId)
    {
        await _service.DeleteVariantAsync(variantId);
        return NoContent();
    }

    [HttpPost("{variantId:int}/images")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AddImage(
        int variantId,
        [FromBody] AddProductVariantImageDto dto)
    {
        return Ok(await _service.AddImageAsync(
            variantId, dto));
    }

    [HttpDelete("images/{imageId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteImage(int imageId)
    {
        await _service.DeleteImageAsync(imageId);
        return NoContent();
    }

    [HttpPatch("product/{productId:int}/enabled")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SetEnabled(
        int productId,
        [FromBody] ToggleVariantsDto dto)
    {
        await _service.SetVariantsEnabledAsync(
            productId, dto.Enabled);

        return Ok(new
        {
            productId,
            hasVariants = dto.Enabled
        });
    }
}

public class ToggleVariantsDto
{
    public bool Enabled { get; set; }
}
