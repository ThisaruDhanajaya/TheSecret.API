
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Vendors;

public class CreateVendorRequest : IValidatableObject
{
    [Required, MaxLength(150)]
    public string BusinessName { get; set; } = "";

    [MaxLength(100)]
    public string? ContactPerson { get; set; }

    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, MaxLength(20)]
    public string Phone { get; set; } = "";

    [MaxLength(250)]
    public string? Address { get; set; }
    [MaxLength(100)]
    public string? District { get; set; }

    [Required, MaxLength(50)]
    public string VendorType { get; set; } = "Supplier";

    [MaxLength(2000)] public string? Description { get; set; }
    [MaxLength(2048)] public string? LogoUrl { get; set; }
    [MaxLength(2048)] public string? BannerUrl { get; set; }
    [MaxLength(2048)] public string? WebsiteUrl { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        foreach (var (name, value, image) in new[] { (nameof(LogoUrl), LogoUrl, true), (nameof(BannerUrl), BannerUrl, true), (nameof(WebsiteUrl), WebsiteUrl, false) })
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            if (image && System.Text.RegularExpressions.Regex.IsMatch(value, @"^/(?:uploads|api/media/images)/[a-zA-Z0-9/_.-]+$")) continue;
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https") || !string.IsNullOrEmpty(uri.UserInfo))
                yield return new ValidationResult("Use an uploaded image or an http:// or https:// address.", new[] { name });
        }
    }
}
