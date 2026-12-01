using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/products/{productId:int}/videos/upload")]
public class ProductVideoUploadController(ApplicationDbContext db, IWebHostEnvironment environment, IProductEnhancedService service) : ControllerBase
{
    [HttpPost, Consumes("multipart/form-data"), RequestSizeLimit(51 * 1024 * 1024)]
    public async Task<IActionResult> Upload(int productId, IFormFile file, [FromForm] string title, CancellationToken ct)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId, ct)) return NotFound();
        if (file.Length is < 12 or > 50 * 1024 * 1024 || string.IsNullOrWhiteSpace(title) || title.Length > 200)
            return BadRequest("Use a title and an MP4 or WebM video up to 50 MB.");
        byte[] header = new byte[12];
        await using (var stream = file.OpenReadStream()) await stream.ReadExactlyAsync(header, ct);
        var mp4 = System.Text.Encoding.ASCII.GetString(header, 4, 4) == "ftyp" && file.ContentType == "video/mp4";
        var webm = header.Take(4).SequenceEqual(new byte[] { 0x1a, 0x45, 0xdf, 0xa3 }) && file.ContentType == "video/webm";
        if (!mp4 && !webm) return BadRequest("Use a valid MP4 or WebM video.");
        var folder = Path.Combine(environment.WebRootPath!, "uploads", "product-videos");
        Directory.CreateDirectory(folder);
        var name = Guid.NewGuid().ToString("N") + (mp4 ? ".mp4" : ".webm");
        var target = Path.Combine(folder, name);
        try
        {
            await using (var output = System.IO.File.Create(target)) await file.CopyToAsync(output, ct);
            return Ok(await service.AddVideoAsync(productId, new VideoRequest { Title = title.Trim(), VideoType = "Uploaded", VideoUrl = "/uploads/product-videos/" + name }, ct));
        }
        catch { if (System.IO.File.Exists(target)) System.IO.File.Delete(target); throw; }
    }
}
