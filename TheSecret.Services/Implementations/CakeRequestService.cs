using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Cakes;
using TheSecret.Models.Entities;
namespace TheSecret.Services.Implementations;
public class CakeRequestService(ApplicationDbContext db)
{
    public Task<List<CakeRequest>> ListAsync(int? customerId = null) => db.CakeRequests.AsNoTracking()
        .Where(x => customerId == null || x.CustomerId == customerId).OrderByDescending(x => x.Id).Take(100).ToListAsync();
    public async Task<CakeRequest> GetAsync(int id, int? customerId = null) => await db.CakeRequests
        .SingleOrDefaultAsync(x => x.Id == id && (customerId == null || x.CustomerId == customerId)) ?? throw new KeyNotFoundException("Cake request not found.");
    public async Task<CakeRequest> CreateAsync(int customerId, CreateCakeRequestDto dto)
    {
        System.ComponentModel.DataAnnotations.Validator.ValidateObject(dto, new(dto), true);
        if (dto.DeliveryDate <= DateTime.UtcNow) throw new ArgumentException("Delivery date must be in the future.");
        var design = dto.CakeDesignId.HasValue ? await db.CakeDesigns.AsNoTracking().SingleOrDefaultAsync(x => x.Id == dto.CakeDesignId && x.IsActive)
            ?? throw new ArgumentException("Choose an active cake design.") : null;
        if (dto.ReferenceImages is null || (design is null && dto.ReferenceImages.Count == 0) || dto.ReferenceImages.Count > 10 || dto.ReferenceImages.Any(x => !ValidImage(x)))
            throw new ArgumentException("Attach between one and ten uploaded reference images.");
        var item = new CakeRequest { CustomerId = customerId, CakeDesignId = design?.Id, DesignName = design?.Name, CakeType = dto.CakeType.Trim(), StartingPrice = design?.StartingPrice, Size = dto.Size.Trim(), Flavor = dto.Flavor.Trim(), Message = dto.Message,
            ContactNumber = dto.ContactNumber.Trim(), DeliveryDate = dto.DeliveryDate, ReferenceImagesJson = JsonSerializer.Serialize(dto.ReferenceImages) };
        db.CakeRequests.Add(item); await db.SaveChangesAsync(); return item;
    }
    public static bool ValidImage(string? url) => url is not null && url.StartsWith("/uploads/requests/", StringComparison.Ordinal)
        && !url.Contains("..") && !url.Contains('\\') && url.Length <= 2048;
    public async Task<CakeRequest> ReviewAsync(int id, int adminId, ReviewCakeRequestDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Notes)) throw new ArgumentException("Review notes are required.");
        var item = await GetAsync(id);
        if (item.Status != "Requested") throw new InvalidOperationException("Only new requests can be reviewed.");
        if (dto.Approve && (dto.QuotedPrice is null or <= 0 or > 10000000)) throw new ArgumentException("A positive quoted price is required.");
        if (item.DeliveryDate <= DateTime.UtcNow) throw new InvalidOperationException("Delivery date has passed.");
        item.Status = dto.Approve ? "Quoted" : "Rejected"; item.QuotedPrice = dto.Approve ? dto.QuotedPrice : null;
        item.AdminNotes = dto.Notes; item.ReviewedById = adminId; item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(); return item;
    }
    public async Task<CakeRequest> DecideAsync(int id, int customerId, bool accept)
    {
        var item = await GetAsync(id, customerId);
        if (item.Status != "Quoted") throw new InvalidOperationException("Only a quoted request can be accepted or declined.");
        if (item.DeliveryDate <= DateTime.UtcNow) throw new InvalidOperationException("Delivery date has passed.");
        item.Status = accept ? "Accepted" : "Declined"; item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(); return item;
    }
    public async Task CancelAsync(int id, int customerId)
    {
        var item = await GetAsync(id, customerId);
        if (item.Status is not ("Requested" or "Quoted")) throw new InvalidOperationException("This request cannot be cancelled.");
        item.Status = "Cancelled"; item.UpdatedAt = DateTime.UtcNow; await db.SaveChangesAsync();
    }
    public Task<List<CakeDesign>> DesignsAsync(bool admin = false) => db.CakeDesigns.AsNoTracking().Where(x => admin || x.IsActive).OrderBy(x => x.CakeType).ThenBy(x => x.StartingPrice).ToListAsync();
    public async Task<CakeDesign> SaveDesignAsync(int? id, SaveCakeDesignDto dto)
    {
        System.ComponentModel.DataAnnotations.Validator.ValidateObject(dto,new(dto),true);
        if (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.CakeType)) throw new ArgumentException("Design name and cake type are required.");
        if (!string.IsNullOrWhiteSpace(dto.ImageUrl) && !(dto.ImageUrl.StartsWith("/api/") || dto.ImageUrl.StartsWith("/uploads/") || Uri.TryCreate(dto.ImageUrl,UriKind.Absolute,out var uri) && uri.Scheme == "https")) throw new ArgumentException("Use an uploaded image or HTTPS image URL.");
        var design = id.HasValue ? await db.CakeDesigns.FindAsync(id.Value) ?? throw new KeyNotFoundException("Design not found.") : new CakeDesign();
        design.Name=dto.Name.Trim(); design.CakeType=dto.CakeType.Trim(); design.Size=dto.Size.Trim(); design.Flavor=dto.Flavor.Trim(); design.Description=dto.Description; design.ImageUrl=dto.ImageUrl; design.StartingPrice=dto.StartingPrice; design.IsActive=dto.IsActive;
        if (!id.HasValue) db.CakeDesigns.Add(design); await db.SaveChangesAsync(); return design;
    }
    public async Task DeactivateDesignAsync(int id) { var design=await db.CakeDesigns.FindAsync(id) ?? throw new KeyNotFoundException("Design not found."); design.IsActive=false; await db.SaveChangesAsync(); }
}

