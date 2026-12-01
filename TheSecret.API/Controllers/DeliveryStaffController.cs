using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.API.Storage;
using TheSecret.Models.DTOs.DeliveryStaff;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController, Route("api/admin/delivery-staff"), Authorize(Roles = "Admin")]
public sealed class DeliveryStaffController(IDeliveryStaffService service, DeliveryStaffPhotoStorage photos) : ControllerBase
{
    [HttpGet, Authorize(Policy = "deliveries.view")]
    public async Task<IActionResult> List() => Ok(await service.ListAsync());
    [HttpPost, Authorize(Policy = "deliveries.create")]
    public async Task<IActionResult> Create(SaveDeliveryStaffRequest request) => StatusCode(201, await service.SaveAsync(null, request));
    [HttpPut("{id:int}"), Authorize(Policy = "deliveries.edit")]
    public async Task<IActionResult> Update(int id, SaveDeliveryStaffRequest request) => Ok(await service.SaveAsync(id, request));
    [HttpDelete("{id:int}"), Authorize(Policy = "deliveries.delete")]
    public async Task<IActionResult> Delete(int id) { await service.DeleteAsync(id); return NoContent(); }

    [HttpPost("{id:int}/photo"), Authorize(Policy = "deliveries.edit")]
    [Consumes("multipart/form-data"), RequestSizeLimit(4 * 1024 * 1024)]
    public async Task<IActionResult> Upload(int id, IFormFile file, CancellationToken ct)
    {
        await service.GetAsync(id);
        var name = await photos.SaveAsync(file, ct);
        string? previous;
        try { previous = await service.SetPhotoAsync(id, name); }
        catch { photos.Delete(name); throw; }
        photos.Delete(previous);
        return Ok(new { photoUrl = $"/api/admin/delivery-staff/{id}/photo?v={name}" });
    }
    [HttpGet("{id:int}/photo"), Authorize(Policy = "deliveries.view")]
    public async Task<IActionResult> Photo(int id)
    {
        var staff = await service.GetAsync(id);
        if (staff.PhotoPath is null || !System.IO.File.Exists(photos.PathFor(staff.PhotoPath))) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-cache";
        var type = Path.GetExtension(staff.PhotoPath) switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
        return PhysicalFile(photos.PathFor(staff.PhotoPath), type);
    }
}
