using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Implementations;

namespace TheSecret.API.Controllers;

[ApiController]
public sealed class MediaImagesController(IWebHostEnvironment environment, IConfiguration configuration) : ControllerBase
{
    private string ImageDirectory => Path.GetFullPath(configuration["Media:ImageDirectory"]
        ?? Path.Combine(environment.ContentRootPath, "App_Data", "uploads", "images"));

    [Authorize(Roles = "Admin")]
    [HttpPost("api/admin/media/images")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile file)
    {
        if (file is null) return BadRequest("Image is required.");
        var image = await ImageFile.ReadAsync(file);
        var name = Guid.NewGuid().ToString("N") + image.Extension;
        Directory.CreateDirectory(ImageDirectory);
        var path = Path.Combine(ImageDirectory, name);
        await using (var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            await destination.WriteAsync(image.Data);
        var url = "/api/media/images/" + name;
        return Created(url, new { imageUrl = url });
    }

    [HttpGet("api/media/images/{name}")]
    public IActionResult GetImage(string name)
    {
        var extension = Path.GetExtension(name);
        if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _)) return NotFound();
        var contentType = extension switch { ".png" => "image/png", ".jpg" => "image/jpeg", ".gif" => "image/gif", ".webp" => "image/webp", _ => null };
        if (contentType is null || name != Path.GetFileName(name)) return NotFound();
        var path = Path.Combine(ImageDirectory, name);
        if (!System.IO.File.Exists(path)) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "public,max-age=31536000,immutable";
        return PhysicalFile(path, contentType, enableRangeProcessing: true);
    }
}
