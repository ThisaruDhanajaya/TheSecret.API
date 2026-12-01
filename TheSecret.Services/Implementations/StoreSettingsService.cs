
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Settings;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class StoreSettingsService : IStoreSettingsService
{
    private readonly ApplicationDbContext _db;

    public StoreSettingsService(ApplicationDbContext db)
    {
        _db = db;
    }

    private static StoreSettingsResponse Map(StoreSetting s) => new()
    {
        StoreName = s.StoreName,
        Description = s.Description,
        City = s.City,
        Address = s.Address,
        ContactPhone = s.ContactPhone,
        ContactEmail = s.ContactEmail,
        DeliveryRadiusKm = s.DeliveryRadiusKm,
        BaseDeliveryFee = s.BaseDeliveryFee,
        FeePerKm = s.FeePerKm,
        Currency = s.Currency,
        OpeningTime = s.OpeningTime,
        ClosingTime = s.ClosingTime,
        IsStoreOpen = s.IsStoreOpen,
        IsDeliveryEnabled = s.IsDeliveryEnabled,
        IsPickupEnabled = s.IsPickupEnabled
    };

    public async Task<StoreSettingsResponse?> GetAsync()
    {
        var setting = await _db.StoreSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == 1);

        return setting == null ? null : Map(setting);
    }

    public async Task<StoreSettingsResponse> UpdateAsync(
        UpdateStoreSettingsRequest request)
    {
        var setting = await _db.StoreSettings.FindAsync(1);

        if (setting == null)
        {
            setting = new StoreSetting { Id = 1 };
            _db.StoreSettings.Add(setting);
        }

        setting.StoreName = request.StoreName.Trim();
        setting.Description = request.Description?.Trim();
        setting.City = request.City.Trim();
        setting.Address = request.Address?.Trim();
        setting.ContactPhone = request.ContactPhone?.Trim();
        setting.ContactEmail = request.ContactEmail?.Trim();
        setting.DeliveryRadiusKm = request.DeliveryRadiusKm;
        setting.BaseDeliveryFee = request.BaseDeliveryFee;
        setting.FeePerKm = request.FeePerKm;
        setting.OpeningTime = request.OpeningTime;
        setting.ClosingTime = request.ClosingTime;
        setting.IsDeliveryEnabled = request.IsDeliveryEnabled;
        setting.IsPickupEnabled = request.IsPickupEnabled;
        setting.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Map(setting);
    }

    public async Task<bool> UpdateStatusAsync(bool isOpen)
    {
        var setting = await _db.StoreSettings.FindAsync(1);

        if (setting == null)
            return false;

        setting.IsStoreOpen = isOpen;
        setting.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return true;
    }
}
