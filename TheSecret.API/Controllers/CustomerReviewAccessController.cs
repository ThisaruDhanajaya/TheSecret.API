using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;

namespace TheSecret.API.Controllers;

[ApiController]
public sealed class CustomerReviewAccessController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet("api/reviews/mine"), Authorize(Roles = "Customer")]
    public async Task<IActionResult> Mine([FromQuery, Range(1, int.MaxValue)] int orderId, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.Role == "Customer" && u.IsActive, ct)) return Forbid();
        if (!await db.Orders.AnyAsync(o => o.Id == orderId && o.UserId == userId, ct)) return NotFound();
        return Ok(await db.ProductReviews.AsNoTracking().Where(r => r.UserId == userId && r.OrderId == orderId)
            .OrderBy(r => r.Id).Select(r => new { r.Id, r.OrderId, r.ProductId, r.ReviewerName, r.Rating, r.Comment,
                r.Status, r.IsVerifiedPurchase, r.CreatedAt, r.Images }).ToListAsync(ct));
    }

    [HttpGet("api/products/{productId:int:min(1)}/reviews/page"), AllowAnonymous]
    public async Task<IActionResult> Page(int productId, [FromQuery, Range(0, int.MaxValue)] int skip = 0,
        [FromQuery, Range(1, 50)] int take = 10, CancellationToken ct = default)
    {
        var query = db.ProductReviews.AsNoTracking().Where(r => r.ProductId == productId && r.Status == "Approved");
        var totalCount = await query.CountAsync(ct);
        var averageRating = await query.AverageAsync(r => (double?)r.Rating, ct) ?? 0;
        var ratingCounts = await query.GroupBy(r => r.Rating).Select(g => new { rating = g.Key, count = g.Count() }).ToListAsync(ct);
        var items = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Skip(skip).Take(take)
            .Select(r => new { r.Id, r.ProductId, r.ReviewerName, r.Rating, r.Comment, r.IsVerifiedPurchase, r.CreatedAt, r.Images }).ToListAsync(ct);
        return Ok(new { items, totalCount, averageRating, ratingCounts });
    }
}
