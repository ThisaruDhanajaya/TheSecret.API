using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Marketing;
using TheSecret.Services.Implementations;

var connection = $@"Server=(localdb)\MSSQLLocalDB;Database=TheSecret_MarketingChecks_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
var now = DateTimeOffset.UtcNow;
var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Marketing:AllowedLinkHosts:0"] = "shop.example.test", ["Marketing:AllowedImageHosts:0"] = "cdn.example.test" }).Build();
var clock = new TestTimeProvider(now);
var checks = 0;
try
{
    await db.Database.MigrateAsync();
    var service = new MarketingService(db, clock, config);
    Check((await service.GetAllBannersAsync()).Count == 0 && (await service.GetActiveBannersAsync()).Count == 0, "empty database returns empty banner lists");
    var first = await service.CreateBannerAsync(Request(" First ", order: 2));
    var second = await service.CreateBannerAsync(Request("Second", order: 1));
    var tied = await service.CreateBannerAsync(Request("Tied", order: 1));
    var inactive = await service.CreateBannerAsync(Request("Inactive", active: false));
    await service.CreateBannerAsync(Request("Future", starts: now.AddHours(1), expires: now.AddHours(2)));
    await service.CreateBannerAsync(Request("Expired", starts: now.AddHours(-2), expires: now));
    Check(first.Title == "First" && first.ImageUrl == "/assets/images/banner.png" && first.LinkUrl == "/products"
        && first.StartsAt.Kind == DateTimeKind.Utc, "creation trims text and exposes UTC timestamps");
    var active = await service.GetActiveBannersAsync();
    Check(active.Select(banner => banner.Id).SequenceEqual(new[] { second.Id, tied.Id, first.Id }), "active list excludes inactive, future, expired banners and sorts ties by ID");
    clock.UtcNow = now.AddHours(-1);
    Check((await service.GetActiveBannersAsync()).Any(banner => banner.Id == first.Id), "start timestamp is inclusive");
    clock.UtcNow = now.AddHours(-1).AddTicks(-1);
    Check(!(await service.GetActiveBannersAsync()).Any(banner => banner.Id == first.Id), "banner is hidden before start");
    clock.UtcNow = now.AddHours(1);
    Check(!(await service.GetActiveBannersAsync()).Any(banner => banner.Id == first.Id), "expiry timestamp is exclusive");
    clock.UtcNow = now;
    Check((await service.GetAllBannersAsync()).Count == 6, "full list includes scheduled, expired, and inactive banners");
    Check(await service.SetBannerStatusAsync(inactive.Id, true) && (await service.GetActiveBannersAsync()).Any(banner => banner.Id == inactive.Id), "status change is persisted");
    var updated = await service.UpdateBannerAsync(first.Id, Request("Updated", order: 0));
    Check(updated is { Title: "Updated", DisplayOrder: 0 } && updated.IsCurrentlyVisible
        && (await service.GetBannerByIdAsync(first.Id))?.Title == "Updated", "update preserves creation time and persists content");
    Check(await service.GetBannerByIdAsync(999) is null && await service.UpdateBannerAsync(999, Request("Missing")) is null
        && !await service.SetBannerStatusAsync(999, true), "missing targets return null or false");
    await Throws<ApiException>(() => service.CreateBannerAsync(Request(" ")), "blank title is rejected");
    await Throws<ApiException>(() => service.CreateBannerAsync(Request("Bad", order: -1)), "negative display order is rejected");
    await Throws<ApiException>(() => service.CreateBannerAsync(Request("Bad", starts: now, expires: now)), "empty schedule is rejected");
    await Throws<ApiException>(() => service.CreateBannerAsync(Request("Bad", link: "javascript:alert(1)")), "script links are rejected");
    await Throws<ApiException>(() => service.CreateBannerAsync(Request("Bad", link: "//other.example.test/path")), "protocol-relative links are rejected");
    Check(await service.DeleteBannerAsync(first.Id) && await service.GetBannerByIdAsync(first.Id) is null && !await service.DeleteBannerAsync(first.Id), "deletion is persisted and repeat deletion returns false");
    var promo = await service.CreateBannerAsync(Request("Promo", position: "PromoSmall"));
    Check((await service.GetActiveBannersByPositionAsync("PromoSmall")).Single().Id == promo.Id, "position query separates placements");
    Check((await service.GetActiveBannersByPositionAsync("Hero")).All(b => b.Position == "Hero"), "hero query excludes other positions");
    foreach (var position in BannerPositions.All)
    {
        var b = await service.CreateBannerAsync(Request(position, position: position));
        Check(b.Position == position && b.MobileImageUrl == "/assets/images/mobile.png" && b.SecondaryImageUrl == "/assets/images/secondary.png"
            && b.PriceText == "From Rs. 6,500" && b.EyebrowText == "Gift collection"
            && b.BackgroundColor == "#FCEEF2" && b.TextColor == "#171A3B" && b.IsCurrentlyVisible, "new fields round-trip for " + position);
    }
    foreach (var position in BannerPositions.All)
    {
        var full = await service.CreateBannerAsync(Request("Finished design", position: position, fullImage: true));
        db.ChangeTracker.Clear();
        Check((await service.GetBannerByIdAsync(full.Id))!.IsFullImage
            && (await service.GetActiveBannersByPositionAsync(position)).Any(b => b.Id == full.Id && b.IsFullImage),
            "full image mode persists and reaches storefront for " + position);
        await service.UpdateBannerAsync(full.Id, Request("Text layout", position: position));
        db.ChangeTracker.Clear();
        Check(!(await service.GetBannerByIdAsync(full.Id))!.IsFullImage, "full image mode can be disabled for " + position);
    }
    await Throws<ApiException>(() => service.GetActiveBannersByPositionAsync("Unknown"), "unknown public placement rejected");
    await Throws<ApiException>(() => service.CreateBannerAsync(Request("Bad", position: "Unknown")), "unknown placement rejected on save");
    await Throws<ApiException>(() => service.CreateBannerAsync(Request("Bad", image: "https://untrusted.example.test/image.png")), "unapproved image host rejected");
    await Throws<ApiException>(() => service.CreateBannerAsync(Request("Bad", link: "https://untrusted.example.test")), "unapproved link host rejected");
    await Throws<ApiException>(() => service.CreateBannerAsync(Request("Bad", link: "/\\evil.test/path")), "backslash link rejected");
    await Throws<ApiException>(() => service.CreateBannerAsync(Request("Bad", color: "red")), "invalid color rejected");
    await Throws<ApiException>(() => service.CreateBannerAsync(Request("Bad", link: "", button: "Shop")), "button without link rejected");
    var approved = await service.CreateBannerAsync(Request("Approved", image: "https://cdn.example.test/banner.png", link: "https://shop.example.test/gifts"));
    Check(approved.ImageUrl.StartsWith("https://cdn.example.test"), "approved HTTPS destinations accepted");
    Check(await service.DeactivateBannerAsync(approved.Id) && !(await service.GetBannerByIdAsync(approved.Id))!.IsActive, "legacy deactivation preserved");
    Check(!await service.DeleteBannerAsync(999) && !await service.DeactivateBannerAsync(999), "missing delete and deactivate return false");
    Console.WriteLine($"Passed {checks} marketing checks against an isolated SQL database.");
}
finally
{
    await db.Database.EnsureDeletedAsync();
    Console.WriteLine("Removed isolated marketing test database.");
}

BannerRequest Request(string title, int order = 0, bool active = true, DateTimeOffset? starts = null, DateTimeOffset? expires = null, string link = "/products", string position = "Hero", string image = " /assets/images/banner.png ", string color = "#FCEEF2", string? button = null, bool fullImage = false) => new()
{
    Title = title, ImageUrl = image, LinkUrl = link, DisplayOrder = order,
    IsFullImage = fullImage, IsActive = active, StartsAt = (starts ?? now.AddHours(-1)).UtcDateTime, ExpiresAt = (expires ?? now.AddHours(1)).UtcDateTime,
    Position = position, MobileImageUrl = "/assets/images/mobile.png", SecondaryImageUrl = "/assets/images/secondary.png",
    EyebrowText = "Gift collection", PriceText = "From Rs. 6,500", BackgroundColor = color, ButtonText = button
};

void Check(bool condition, string name)
{
    if (!condition) throw new Exception("Failed: " + name);
    checks++; Console.WriteLine("PASS: " + name);
}

async Task Throws<TException>(Func<Task> action, string name) where TException : Exception
{
    try { await action(); }
    catch (TException) { Check(true, name); return; }
    throw new Exception("Expected " + typeof(TException).Name + ": " + name);
}

sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => UtcNow;
}
