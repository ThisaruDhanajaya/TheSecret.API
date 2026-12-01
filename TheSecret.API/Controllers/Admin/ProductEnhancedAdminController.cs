
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/products")]
public class ProductEnhancedAdminController : ControllerBase
{
    private readonly IProductEnhancedService _service;

    public ProductEnhancedAdminController(
        IProductEnhancedService service)
    {
        _service = service;
    }

    // MEDIA

    [HttpGet("{productId:int}/media")]
    public async Task<IActionResult> GetMedia(
        int productId, CancellationToken ct)
        => Ok(await _service.GetMediaAsync(productId, false, ct));

    [HttpPost("{productId:int}/media")]
    public async Task<IActionResult> AddMedia(
        int productId, [FromBody] MediaRequest request,
        CancellationToken ct)
        => Ok(await _service.AddMediaAsync(productId, request, ct));

    [HttpPut("media/{id:int}")]
    public async Task<IActionResult> UpdateMedia(
        int id, [FromBody] MediaRequest request,
        CancellationToken ct)
        => await _service.UpdateMediaAsync(id, request, ct)
            ? NoContent() : NotFound();

    [HttpDelete("media/{id:int}")]
    public async Task<IActionResult> DeleteMedia(
        int id, CancellationToken ct)
        => await _service.DeleteMediaAsync(id, ct)
            ? NoContent() : NotFound();

    // VIDEOS

    [HttpGet("{productId:int}/videos")]
    public async Task<IActionResult> GetVideos(
        int productId, CancellationToken ct)
        => Ok(await _service.GetVideosAsync(productId, false, ct));

    [HttpPost("{productId:int}/videos")]
    public async Task<IActionResult> AddVideo(
        int productId, [FromBody] VideoRequest request,
        CancellationToken ct)
        => Ok(await _service.AddVideoAsync(productId, request, ct));

    [HttpPut("videos/{id:int}")]
    public async Task<IActionResult> UpdateVideo(
        int id, [FromBody] VideoRequest request,
        CancellationToken ct)
        => await _service.UpdateVideoAsync(id, request, ct)
            ? NoContent() : NotFound();

    [HttpDelete("videos/{id:int}")]
    public async Task<IActionResult> DeleteVideo(
        int id, CancellationToken ct)
        => await _service.DeleteVideoAsync(id, ct)
            ? NoContent() : NotFound();

    // A+ CONTENT

    [HttpGet("{productId:int}/content")]
    public async Task<IActionResult> GetContent(
        int productId, CancellationToken ct)
        => Ok(await _service.GetSectionsAsync(productId, false, ct));

    [HttpPost("{productId:int}/content")]
    public async Task<IActionResult> AddContent(
        int productId, [FromBody] ContentSectionRequest request,
        CancellationToken ct)
        => Ok(await _service.AddSectionAsync(productId, request, ct));

    [HttpPut("content/{id:int}")]
    public async Task<IActionResult> UpdateContent(
        int id, [FromBody] ContentSectionRequest request,
        CancellationToken ct)
        => await _service.UpdateSectionAsync(id, request, ct)
            ? NoContent() : NotFound();

    [HttpDelete("content/{id:int}")]
    public async Task<IActionResult> DeleteContent(
        int id, CancellationToken ct)
        => await _service.DeleteSectionAsync(id, ct)
            ? NoContent() : NotFound();

    // SPECIFICATIONS

    [HttpGet("{productId:int}/specifications")]
    public async Task<IActionResult> GetSpecifications(
        int productId, CancellationToken ct)
        => Ok(await _service.GetSpecificationsAsync(productId, ct));

    [HttpPost("{productId:int}/specifications")]
    public async Task<IActionResult> AddSpecification(
        int productId, [FromBody] SpecificationRequest request,
        CancellationToken ct)
        => Ok(await _service.AddSpecificationAsync(
            productId, request, ct));

    [HttpPut("specifications/{id:int}")]
    public async Task<IActionResult> UpdateSpecification(
        int id, [FromBody] SpecificationRequest request,
        CancellationToken ct)
        => await _service.UpdateSpecificationAsync(id, request, ct)
            ? NoContent() : NotFound();

    [HttpDelete("specifications/{id:int}")]
    public async Task<IActionResult> DeleteSpecification(
        int id, CancellationToken ct)
        => await _service.DeleteSpecificationAsync(id, ct)
            ? NoContent() : NotFound();
}
