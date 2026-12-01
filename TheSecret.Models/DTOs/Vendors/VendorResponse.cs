
namespace TheSecret.Models.DTOs.Vendors;

public sealed class VendorResponse
{
    public int Id { get; set; }
    public string BusinessName { get; set; } = "";
    public string? ContactPerson { get; set; }
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? District { get; set; }
    public string VendorType { get; set; } = "";
    public bool IsActive { get; set; }
    public string? Address { get; set; }
    public string? Description { get; set; }
    public string? LogoUrl { get; set; }
    public string? BannerUrl { get; set; }
    public string? WebsiteUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public int ProductCount { get; set; }
}
