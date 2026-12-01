using TheSecret.Utility.Helpers;
using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Services.Implementations;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController, Authorize(Roles = "Customer")]
public sealed class ReviewPhotosController(ApplicationDbContext db, IWebHostEnvironment environment, IConfiguration configuration) : ControllerBase
{
    [HttpPost("api/reviews/{id:int:min(1)}/photos")]
    [Consumes("multipart/form-data"), RequestSizeLimit(27 * 1024 * 1024)]
    public async Task<IActionResult> Upload(int id, [FromForm] List<IFormFile> files, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var owner)) return Unauthorized();
        if (files.Count is < 1 or > 5) throw ApiException.Invalid("Choose up to 5 review photos.");
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var review = await db.ProductReviews.SingleOrDefaultAsync(r => r.Id == id && r.UserId == owner, ct);
        if (review is null) return NotFound();
        if (!await db.Users.AnyAsync(u => u.Id == owner && u.Role == "Customer" && u.IsActive, ct)
            || !await db.Orders.AnyAsync(o => o.Id == review.OrderId && o.UserId == owner && o.Status == "Delivered"
                && o.Items.Any(i => i.ProductId == review.ProductId), ct)) return Forbid();
        if (review.Images.Count + files.Count > 5) throw ApiException.Invalid("A review can have up to 5 photos.");
        var images = new List<(byte[] Data, string Extension)>();
        foreach (var file in files) {
            var image = await ImageFile.ReadAsync(file);
            images.Add((image.Data, image.Extension));
        }
        var directory = Path.GetFullPath(configuration["Media:ImageDirectory"]
            ?? Path.Combine(environment.ContentRootPath, "App_Data", "uploads", "images"));
        Directory.CreateDirectory(directory);
        var written = new List<string>();
        try {
            foreach (var image in images) {
                var name = Guid.NewGuid().ToString("N") + image.Extension;
                var path = Path.Combine(directory, name);
                written.Add(path);
                await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    await stream.WriteAsync(image.Data, ct);
                review.Images.Add("/api/media/images/" + name);
            }
            review.Status = "Pending";
            review.IsApproved = false;
            review.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return Ok(new { images = review.Images });
        } catch {
            foreach (var path in written) System.IO.File.Delete(path);
            throw;
        }
    }
}

