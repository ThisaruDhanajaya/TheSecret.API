
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Settings;

public sealed class UpdateStoreSettingsRequest
    : IValidatableObject
{
    [Required, MaxLength(150)]
    public string StoreName { get; init; } = "";

    [MaxLength(200)]
    public string? Description { get; init; }

    [Required, MaxLength(150)]
    public string City { get; init; } = "";

    [MaxLength(200)]
    public string? Address { get; init; }

    [Phone, MaxLength(20)]
    public string? ContactPhone { get; init; }

    [EmailAddress, MaxLength(255)]
    public string? ContactEmail { get; init; }

    [Range(typeof(decimal), "0.1", "100")]
    public decimal DeliveryRadiusKm { get; init; }

    [Range(typeof(decimal), "0", "1000000")]
    public decimal BaseDeliveryFee { get; init; }

    [Range(typeof(decimal), "0", "1000000")]
    public decimal FeePerKm { get; init; }

    public TimeOnly OpeningTime { get; init; }

    public TimeOnly ClosingTime { get; init; }

    public bool IsDeliveryEnabled { get; init; }
    public bool IsPickupEnabled { get; init; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext context)
    {
        if (ClosingTime <= OpeningTime)
            yield return new ValidationResult(
                "Closing time must be after opening time.");
    }
}
