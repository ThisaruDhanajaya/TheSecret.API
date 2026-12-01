
namespace TheSecret.Models.DTOs.Users;

public sealed class UserProfileResponse
{
    public int Id { get; init; }
    public string FullName { get; init; } = "";
    public string Email { get; init; } = "";
    public string? PhoneNumber { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string Role { get; init; } = "Customer";
}
