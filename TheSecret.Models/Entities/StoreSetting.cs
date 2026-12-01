
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TheSecret.Models.Entities;

public class StoreSetting
{
    public int Id { get; set; } = 1;

    [Required, MaxLength(150)]
    public string StoreName { get; set; } = "The Secret Gift";

    [MaxLength(200)]
    public string? Description { get; set; }

    [MaxLength(150)]
    public string City { get; set; } = "Kurunegala";

    [MaxLength(200)]
    public string? Address { get; set; }

    [MaxLength(20)]
    public string? ContactPhone { get; set; }

    [MaxLength(2048)] public string? WebsiteUrl { get; set; }
    [MaxLength(2048)] public string? LogoUrl { get; set; }
    [MaxLength(7)] public string? PrimaryColor { get; set; }
    [MaxLength(7)] public string? AccentColor { get; set; }

    [EmailAddress, MaxLength(255)]
    public string? ContactEmail { get; set; }

    public decimal DeliveryRadiusKm { get; set; } = 5m;

    [Column(TypeName = "decimal(18,2)")]
    public decimal BaseDeliveryFee { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal FeePerKm { get; set; }

    [MaxLength(3)]
    public string Currency { get; set; } = "LKR";

    public TimeOnly OpeningTime { get; set; } = new(9, 0);

    public TimeOnly ClosingTime { get; set; } = new(19, 0);

    public bool IsAiChatEnabled { get; set; } = true;
    public bool IsSupportChatEnabled { get; set; } = true;

    public bool IsStoreOpen { get; set; } = true;

    public bool IsDeliveryEnabled { get; set; } = true;
    public bool IsPickupEnabled { get; set; }
    [MaxLength(8000)] public string? PaymentConfigurationJson { get; set; }

    public DateTime UpdatedAt { get; set; } =
        DateTime.UtcNow;
}
