
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Addresses;

public sealed class AddressRequest
{
    [Required, MaxLength(100)]
    public string RecipientName { get; init; } = "";

    [Required, Phone, MaxLength(20)]
    public string PhoneNumber { get; init; } = "";

    [Required, MaxLength(200)]
    public string AddressLine1 { get; init; } = "";

    [MaxLength(200)]
    public string? AddressLine2 { get; init; }

    [Required, MaxLength(100)]
    public string City { get; init; } = "";

    [MaxLength(100)]
    public string? District { get; init; }

    [MaxLength(20)]
    public string? PostalCode { get; init; }

    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }

    public bool IsDefault { get; init; }
}
