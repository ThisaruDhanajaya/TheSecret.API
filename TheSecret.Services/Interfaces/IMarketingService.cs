
using TheSecret.Models.DTOs.Marketing;

namespace TheSecret.Services.Interfaces;

public interface IMarketingService
{
    Task<IReadOnlyList<BannerResponse>>
        GetActiveBannersAsync();

    Task<IReadOnlyList<BannerResponse>>
        GetAllBannersAsync();

    Task<BannerResponse?> GetBannerByIdAsync(int id);

    Task<BannerResponse> CreateBannerAsync(
        BannerRequest request);

    Task<BannerResponse?> UpdateBannerAsync(
        int id, BannerRequest request);

    Task<bool> DeactivateBannerAsync(int id);

    Task<IReadOnlyList<BannerResponse>> GetActiveBannersByPositionAsync(string position);
    Task<bool> SetBannerStatusAsync(int id, bool isActive);
    Task<bool> DeleteBannerAsync(int id);
}
