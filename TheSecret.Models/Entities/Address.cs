
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class Address
{
    public int Id { get; set; }

    public int UserId { get; set; }

    [Required, MaxLength(100)]
    public string RecipientName { get; set; } = "";

    [Required, MaxLength(20)]
    public string PhoneNumber { get; set; } = "";

    [Required, MaxLength(200)]
    public string AddressLine1 { get; set; } = "";

    [MaxLength(200)]
    public string? AddressLine2 { get; set; }

    [Required, MaxLength(100)]
    public string City { get; set; } = "";

    [MaxLength(100)]
    public string? District { get; set; }

    [MaxLength(20)]
    public string? PostalCode { get; set; }

    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    public bool IsDefault { get; set; }
}
