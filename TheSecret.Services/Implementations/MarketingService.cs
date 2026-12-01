using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Marketing;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class MarketingService(ApplicationDbContext db, TimeProvider clock, IConfiguration configuration) : IMarketingService
{
    private static BannerResponse Map(MarketingBanner b, DateTime now) => new()
    {
        Id = b.Id, Title = b.Title, Subtitle = b.Subtitle,
        ImageUrl = b.ImageUrl, MobileImageUrl = b.MobileImageUrl, SecondaryImageUrl = b.SecondaryImageUrl,
        LinkUrl = b.LinkUrl, ButtonText = b.ButtonText, Position = b.Position,
        EyebrowText = b.EyebrowText, PriceText = b.PriceText,
        BackgroundColor = b.BackgroundColor, TextColor = b.TextColor,
        DisplayOrder = b.DisplayOrder, IsActive = b.IsActive, IsFullImage = b.IsFullImage,
        IsCurrentlyVisible = b.IsActive && b.StartsAt <= now && b.ExpiresAt > now,
        StartsAt = DateTime.SpecifyKind(b.StartsAt, DateTimeKind.Utc),
        ExpiresAt = DateTime.SpecifyKind(b.ExpiresAt, DateTimeKind.Utc)
    };

    public Task<IReadOnlyList<BannerResponse>> GetActiveBannersAsync() => GetVisibleAsync(null);

    public Task<IReadOnlyList<BannerResponse>> GetActiveBannersByPositionAsync(string position)
    {
        if (!BannerPositions.All.Contains(position)) throw ApiException.Invalid("Unknown banner position.");
        return GetVisibleAsync(position);
    }

    private async Task<IReadOnlyList<BannerResponse>> GetVisibleAsync(string? position)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var query = db.MarketingBanners.AsNoTracking()
            .Where(b => b.IsActive && b.StartsAt <= now && b.ExpiresAt > now);
        if (position is not null) query = query.Where(b => b.Position == position);
        var banners = await query.OrderBy(b => b.DisplayOrder).ThenBy(b => b.Id).ToListAsync();
        return banners.Select(b => Map(b, now)).ToList();
    }

    public async Task<IReadOnlyList<BannerResponse>> GetAllBannersAsync()
    {
        var banners = await db.MarketingBanners.AsNoTracking()
            .OrderBy(b => b.DisplayOrder).ThenBy(b => b.Id).ToListAsync();
        var now = clock.GetUtcNow().UtcDateTime;
        return banners.Select(b => Map(b, now)).ToList();
    }

    public async Task<BannerResponse?> GetBannerByIdAsync(int id)
    {
        var banner = await db.MarketingBanners.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
        return banner is null ? null : Map(banner, clock.GetUtcNow().UtcDateTime);
    }

    public async Task<BannerResponse> CreateBannerAsync(BannerRequest request)
    {
        Validate(request);
        var banner = new MarketingBanner { CreatedAt = clock.GetUtcNow().UtcDateTime };
        Apply(banner, request);
        db.MarketingBanners.Add(banner);
        await db.SaveChangesAsync();
        return Map(banner, clock.GetUtcNow().UtcDateTime);
    }

    public async Task<BannerResponse?> UpdateBannerAsync(int id, BannerRequest request)
    {
        Validate(request);
        var banner = await db.MarketingBanners.FindAsync(id);
        if (banner is null) return null;
        Apply(banner, request);
        await db.SaveChangesAsync();
        return Map(banner, clock.GetUtcNow().UtcDateTime);
    }

    public Task<bool> DeactivateBannerAsync(int id) => SetBannerStatusAsync(id, false);

    public async Task<bool> SetBannerStatusAsync(int id, bool isActive)
    {
        var banner = await db.MarketingBanners.FindAsync(id);
        if (banner is null) return false;
        banner.IsActive = isActive;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteBannerAsync(int id)
    {
        var banner = await db.MarketingBanners.FindAsync(id);
        if (banner is null) return false;
        db.MarketingBanners.Remove(banner);
        await db.SaveChangesAsync();
        return true;
    }

    private void Validate(BannerRequest request)
    {
        var context = new ValidationContext(request);
        context.InitializeServiceProvider(type => type == typeof(IConfiguration) ? configuration : null);
        var results = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, context, results, validateAllProperties: true))
            throw ApiException.Invalid(string.Join(" ", results.Select(result => result.ErrorMessage)));
    }

    private static DateTime Utc(DateTime value) => value.Kind == DateTimeKind.Unspecified
        ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();

    private static void Apply(MarketingBanner banner, BannerRequest request)
    {
        banner.Title = request.Title.Trim();
        banner.Subtitle = request.Subtitle?.Trim();
        banner.ImageUrl = request.ImageUrl.Trim();
        banner.MobileImageUrl = request.MobileImageUrl?.Trim();
        banner.SecondaryImageUrl = request.SecondaryImageUrl?.Trim();
        banner.LinkUrl = request.LinkUrl?.Trim();
        banner.ButtonText = request.ButtonText?.Trim();
        banner.Position = request.Position;
        banner.EyebrowText = request.EyebrowText?.Trim();
        banner.PriceText = request.PriceText?.Trim();
        banner.BackgroundColor = request.BackgroundColor;
        banner.TextColor = request.TextColor;
        banner.DisplayOrder = request.DisplayOrder;
        banner.IsActive = request.IsActive;
        banner.IsFullImage = request.IsFullImage;
        banner.StartsAt = Utc(request.StartsAt);
        banner.ExpiresAt = Utc(request.ExpiresAt);
    }
}
