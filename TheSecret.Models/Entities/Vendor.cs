
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class Vendor
{
    public int Id { get; set; }

    [Required, MaxLength(150)]
    public string BusinessName { get; set; } = "";

    [MaxLength(2000)] public string? Description { get; set; }
    [MaxLength(2048)] public string? LogoUrl { get; set; }
    [MaxLength(2048)] public string? BannerUrl { get; set; }
    [MaxLength(2048)] public string? WebsiteUrl { get; set; }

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

    [MaxLength(50)]
    public string VendorType { get; set; } = "Supplier";

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<VendorProduct> VendorProducts { get; set; } = new();
    public List<VendorBranch> VendorBranches { get; set; } = new();
}
