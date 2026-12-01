using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Wishlist;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Authorize]
[Route("api/wishlist")]
public class WishlistController : ControllerBase
{
    private readonly IWishlistService _service;

    public WishlistController(IWishlistService service)
    {
        _service = service;
    }

    private int? GetUserId()
    {
        var value = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        return int.TryParse(value, out var userId)
            ? userId
            : null;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var wishlist = await _service.GetAllAsync(userId.Value);
        return Ok(wishlist);
    }

    [HttpPost]
    public async Task<IActionResult> Add(
        [FromBody] AddWishlistRequest request)
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var result = await _service.AddAsync(
            userId.Value, request.ProductId);

        if (result == null)
            return NotFound(new
            {
                message = "Product not found."
            });

        return Ok(result);
    }

    [HttpDelete("{productId:int}")]
    public async Task<IActionResult> Remove(int productId)
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var removed = await _service.RemoveAsync(
            userId.Value, productId);

        if (!removed)
            return NotFound(new
            {
                message = "Product not found in wishlist."
            });

        return Ok(new
        {
            message = "Product removed from wishlist."
        });
    }

    [HttpGet("check/{productId:int}")]
    public async Task<IActionResult> Check(int productId)
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var exists = await _service.ExistsAsync(
            userId.Value, productId);

        return Ok(new
        {
            productId,
            isWishlisted = exists
        });
    }
}