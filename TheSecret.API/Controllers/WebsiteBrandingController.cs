using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

namespace TheSecret.API.Controllers;

public sealed class WebsiteBrandingRequest : IValidatableObject
{
    [Required, StringLength(150)] public string WebsiteName { get; set; } = "The Secret";
    [StringLength(20), RegularExpression(@"^$|^[+\d][\d\s().-]{5,19}$")]
    public string Hotline { get; set; } = "";
    [StringLength(2048)] public string WebsiteUrl { get; set; } = "";
    [StringLength(2048)] public string LogoUrl { get; set; } = "";
    [Required, RegularExpression("^#[a-fA-F0-9]{6}$")] public string PrimaryColor { get; set; } = "#15718a";
    [Required, RegularExpression("^#[a-fA-F0-9]{6}$")] public string AccentColor { get; set; } = "#ae5913";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(WebsiteUrl) && !IsWebUrl(WebsiteUrl))
            yield return new ValidationResult("Enter an http:// or https:// website address.", new[] { nameof(WebsiteUrl) });
        if (!string.IsNullOrEmpty(LogoUrl) && !IsWebUrl(LogoUrl)
            && !System.Text.RegularExpressions.Regex.IsMatch(LogoUrl, @"^/(?:uploads|api/media/images)/[a-zA-Z0-9/_.-]+$"))
            yield return new ValidationResult("Use an uploaded logo or an http:// or https:// image address.", new[] { nameof(LogoUrl) });
    }

    private static bool IsWebUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == "http" || uri.Scheme == "https") && string.IsNullOrEmpty(uri.UserInfo);

    public static WebsiteBrandingRequest From(StoreSetting? settings) => new()
    {
        WebsiteName = settings?.StoreName ?? "The Secret",
        Hotline = settings?.ContactPhone ?? "",
        WebsiteUrl = settings?.WebsiteUrl ?? "",
        LogoUrl = settings?.LogoUrl ?? "",
        PrimaryColor = settings?.PrimaryColor ?? "#15718a",
        AccentColor = settings?.AccentColor ?? "#ae5913",
    };
}

[ApiController]
public sealed class WebsiteBrandingController(ApplicationDbContext db) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("api/store/branding")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var settings = await db.StoreSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == 1, cancellationToken);
        return Ok(WebsiteBrandingRequest.From(settings));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("api/admin/settings/branding")]
    public async Task<IActionResult> Save(WebsiteBrandingRequest request, CancellationToken cancellationToken)
    {
        var settings = await db.StoreSettings.FirstOrDefaultAsync(s => s.Id == 1, cancellationToken);
        if (settings is null)
        {
            settings = new StoreSetting { Id = 1 };
            db.StoreSettings.Add(settings);
        }
        settings.StoreName = request.WebsiteName.Trim();
        settings.ContactPhone = request.Hotline?.Trim();
        settings.WebsiteUrl = request.WebsiteUrl?.Trim();
        settings.LogoUrl = request.LogoUrl?.Trim();
        settings.PrimaryColor = request.PrimaryColor;
        settings.AccentColor = request.AccentColor;
        settings.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(WebsiteBrandingRequest.From(settings));
    }
}
