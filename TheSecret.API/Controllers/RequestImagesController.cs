using TheSecret.Utility.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace TheSecret.API.Controllers;
[ApiController, Authorize(Roles = "Customer,Admin"), Route("api/request-images")]
public class RequestImagesController(IWebHostEnvironment environment) : ControllerBase
{
    [HttpPost, Consumes("multipart/form-data"), RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        var image = await ImageFile.ReadAsync(file);
        var folder = Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "uploads", "requests");
        Directory.CreateDirectory(folder);
        var name = Guid.NewGuid().ToString("N") + image.Extension;
        var path = Path.Combine(folder, name);
        try { await System.IO.File.WriteAllBytesAsync(path, image.Data, ct); }
        catch { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); throw; }
        return Ok(new { url = "/uploads/requests/" + name });
    }
}

