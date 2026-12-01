
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers.Customer;

[ApiController]
[Route("api/products")]
public class ProductEnhancedDetailsController : ControllerBase
{
    private readonly IProductEnhancedService _service;

    public ProductEnhancedDetailsController(
        IProductEnhancedService service, TheSecret.Services.Implementations.CatalogAttributeService attributes)
    {
        _service = service;
        _attributes = attributes;
    }
    private readonly TheSecret.Services.Implementations.CatalogAttributeService _attributes;

    [HttpGet("{productId:int}/enhanced-details")]
    public async Task<IActionResult> GetEnhancedDetails(
        int productId, CancellationToken ct)
    {
        var media = await _service.GetMediaAsync(
            productId, true, ct);

        var videos = await _service.GetVideosAsync(
            productId, true, ct);

        var sections = await _service.GetSectionsAsync(
            productId, true, ct);

        var specifications =
            await _service.GetSpecificationsAsync(productId, ct);
        specifications.AddRange(await _attributes.PublicSpecificationsAsync(productId));

        return Ok(new
        {
            ProductId = productId,
            Media = media,
            Videos = videos,
            ContentSections = sections,
            Specifications = specifications
        });
    }
}
