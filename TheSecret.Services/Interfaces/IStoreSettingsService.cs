
using TheSecret.Models.DTOs.Settings;

namespace TheSecret.Services.Interfaces;

public interface IStoreSettingsService
{
    Task<StoreSettingsResponse?> GetAsync();

    Task<StoreSettingsResponse> UpdateAsync(
        UpdateStoreSettingsRequest request);

    Task<bool> UpdateStatusAsync(bool isOpen);
}
