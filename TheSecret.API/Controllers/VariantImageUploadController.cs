
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.ProductVariants;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/admin/variant-images")]
[Authorize(Roles = "Admin")]
public class VariantImageUploadController : ControllerBase
{
    private readonly IWebHostEnvironment _environment;
    private readonly IProductVariantService _variants;

    private const long MaxFileSize = 5 * 1024 * 1024;

    public VariantImageUploadController(
        IWebHostEnvironment environment,
        IProductVariantService variants)
    {
        _environment = environment;
        _variants = variants;
    }

    [HttpPost("{variantId:int}/upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxFileSize + 1024 * 1024)]
    public async Task<IActionResult> Upload(
        int variantId,
        IFormFile file,
        [FromForm] bool isPrimary = false)
    {
        if (file == null || file.Length == 0)
            return BadRequest("Image is required.");

        if (file.Length > MaxFileSize)
            return BadRequest("Maximum image size is 5 MB.");

        string ext;
        byte[] signature = new byte[12];

        await using (var stream = file.OpenReadStream())
        {
            int count = await stream.ReadAsync(
                signature.AsMemory(0, signature.Length));

            if (count < 12)
                return BadRequest("Invalid image.");

            bool jpeg = signature[0] == 0xFF &&
                        signature[1] == 0xD8 &&
                        signature[2] == 0xFF;

            bool png = signature.Take(8).SequenceEqual(
                new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

            bool webp =
                System.Text.Encoding.ASCII.GetString(
                    signature, 0, 4) == "RIFF" &&
                System.Text.Encoding.ASCII.GetString(
                    signature, 8, 4) == "WEBP";

            if (jpeg && file.ContentType == "image/jpeg")
                ext = ".jpg";
            else if (png && file.ContentType == "image/png")
                ext = ".png";
            else if (webp && file.ContentType == "image/webp")
                ext = ".webp";
            else
                return BadRequest(
                    "Only JPEG, PNG and WebP images are supported.");
        }

        // Validate the target variant before saving.
        var all = await _variants.GetVariantsAsync(
            await GetProductIdAsync(variantId));

        if (!all.Any(x => x.Id == variantId))
            return NotFound("Variant not found.");

        string webRoot = _environment.WebRootPath ??
            Path.Combine(_environment.ContentRootPath, "wwwroot");

        string folder = Path.Combine(
            webRoot, "uploads", "variants");

        Directory.CreateDirectory(folder);

        string filename = $"{Guid.NewGuid():N}{ext}";
        string path = Path.Combine(folder, filename);

        try
        {
            await using var output = System.IO.File.Create(path);
            await file.CopyToAsync(output);

            string url = $"/uploads/variants/{filename}";

            var result = await _variants.AddImageAsync(
                variantId,
                new AddProductVariantImageDto
                {
                    ImageUrl = url,
                    IsPrimary = isPrimary
                });

            return Ok(result);
        }
        catch
        {
            if (System.IO.File.Exists(path))
                System.IO.File.Delete(path);

            throw;
        }
    }

    private async Task<int> GetProductIdAsync(int variantId)
    {
        // Replace this helper with direct lookup via your
        // existing database/service.
        // It must return the real parent ProductId.
        var db = HttpContext.RequestServices.GetRequiredService<TheSecret.Data.Context.ApplicationDbContext>();
        var variant = await db.ProductVariants.FindAsync(variantId) ?? throw new KeyNotFoundException("Variant not found.");
        return variant.ProductId;
    }
}

