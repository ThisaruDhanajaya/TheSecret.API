using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.DeliveryStaff;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class DeliveryStaffService(ApplicationDbContext db) : IDeliveryStaffService
{
    private static DeliveryStaffResponse Map(DeliveryStaff s) => new(s.Id, s.FullName, s.Phone,
        s.Email, s.VehicleNumber, s.Notes, s.IsActive,
        s.PhotoPath is null ? null : $"/api/admin/delivery-staff/{s.Id}/photo?v={s.PhotoPath}");

    public async Task<IReadOnlyList<DeliveryStaffResponse>> ListAsync() =>
        (await db.DeliveryStaff.AsNoTracking().Where(s => !s.IsDeleted).OrderBy(s => s.FullName).ToListAsync()).Select(Map).ToList();

    public async Task<DeliveryStaff> GetAsync(int id) =>
        await db.DeliveryStaff.SingleOrDefaultAsync(s => s.Id == id && !s.IsDeleted)
        ?? throw ApiException.Missing("Delivery staff member not found.");

    public async Task<DeliveryStaffResponse> SaveAsync(int? id, SaveDeliveryStaffRequest request)
    {
        var name = request.FullName.Trim();
        var phone = request.Phone.Trim();
        if (name.Length == 0 || phone.Length == 0) throw ApiException.Invalid("Name and phone are required.");
        var staff = id.HasValue ? await GetAsync(id.Value) : new DeliveryStaff();
        staff.FullName = name;
        staff.Phone = phone;
        staff.Email = Clean(request.Email);
        staff.VehicleNumber = Clean(request.VehicleNumber);
        staff.Notes = Clean(request.Notes);
        staff.IsActive = request.IsActive;
        if (!id.HasValue) db.DeliveryStaff.Add(staff);
        await db.SaveChangesAsync();
        return Map(staff);
    }

    public async Task DeleteAsync(int id)
    {
        var staff = await GetAsync(id);
        if (await db.Deliveries.AnyAsync(d => d.DeliveryStaffId == id && d.Status != "Delivered" && d.Status != "Cancelled"))
            throw ApiException.Conflict("Reassign or complete this staff member's deliveries before removing them.");
        staff.IsDeleted = true;
        staff.IsActive = false;
        await db.SaveChangesAsync();
    }

    public async Task<string?> SetPhotoAsync(int id, string path)
    {
        var staff = await GetAsync(id);
        var previous = staff.PhotoPath;
        staff.PhotoPath = path;
        await db.SaveChangesAsync();
        return previous;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
