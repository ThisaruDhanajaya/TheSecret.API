
namespace TheSecret.Models.DTOs.Settings;

public sealed class StoreSettingsResponse
{
    public string StoreName { get; init; } = "";
    public string? Description { get; init; }
    public string City { get; init; } = "";
    public string? Address { get; init; }
    public string? ContactPhone { get; init; }
    public string? ContactEmail { get; init; }
    public decimal DeliveryRadiusKm { get; init; }
    public decimal BaseDeliveryFee { get; init; }
    public decimal FeePerKm { get; init; }
    public string Currency { get; init; } = "LKR";
    public TimeOnly OpeningTime { get; init; }
    public TimeOnly ClosingTime { get; init; }
    public bool IsStoreOpen { get; init; }
    public bool IsDeliveryEnabled { get; init; }
    public bool IsPickupEnabled { get; init; }
}
