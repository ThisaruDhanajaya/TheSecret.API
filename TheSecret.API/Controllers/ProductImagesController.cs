
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Interfaces;
using TheSecret.Models.DTOs.Products;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/products/{productId:int}/images")]
public class ProductImagesController : ControllerBase
{
    private readonly IProductImageService _service;

    public ProductImagesController(
        IProductImageService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(int productId)
    {
        var images = await _service.GetAllAsync(productId);
        return Ok(images);
    }

    [HttpGet("{imageId:int}/content")]
    public async Task<IActionResult> Content(int productId, int imageId)
    {
        var image = await _service.GetContentAsync(productId, imageId);
        if (image is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(image.Data, image.ContentType);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Upload(
        int productId,
        IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("Image is required.");

        var image = await _service.UploadAsync(productId, file);

        return image == null
            ? NotFound("Product not found.")
            : StatusCode(201, image);
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{imageId:int}/primary")]
    public async Task<IActionResult> SetPrimary(
        int productId, int imageId)
    {
        var success = await _service.SetPrimaryAsync(
            productId, imageId);

        return success ? NoContent() : NotFound();
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("order")]
    public async Task<IActionResult> Reorder(int productId, [FromBody] ProductImageOrderRequest request) =>
        await _service.ReorderAsync(productId, request.ImageIds) ? NoContent() : NotFound();

    [Authorize(Roles = "Admin")]
    [HttpDelete("{imageId:int}")]
    public async Task<IActionResult> Delete(
        int productId, int imageId)
    {
        var success = await _service.DeleteAsync(
            productId, imageId);

        return success ? NoContent() : NotFound();
    }
}
