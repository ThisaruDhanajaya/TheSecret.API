using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Users;

public sealed class UpdateCustomerProfileRequest
{
    [Required, MaxLength(100)]
    public string FullName { get; init; } = "";

    [Phone, MaxLength(20)]
    public string? PhoneNumber { get; init; }

    public DateOnly? DateOfBirth { get; init; }
}
