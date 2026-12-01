
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Reviews;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/products/{productId:int}/reviews")]
public sealed class ProductReviewsController : ControllerBase
{
    private readonly IReviewService _service;

    public ProductReviewsController(IReviewService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(int productId)
    {
        return Ok(await _service.GetProductReviewsAsync(productId));
    }

    [HttpGet("rating")]
    public async Task<IActionResult> GetRating(int productId)
    {
        var average = await _service.GetAverageRatingAsync(productId);
        return Ok(new { productId, averageRating = average });
    }

    [Authorize(Roles = "Customer")]
    [HttpPost]
    public async Task<IActionResult> Create(
        int productId, [FromBody] ReviewRequest request)
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(claim, out var userId))
            return Unauthorized();

        var result = await _service.CreateAsync(
            productId, userId, request);

        return result == null
            ? BadRequest("Order not eligible or review already exists.")
            : StatusCode(201, result);
    }
}
