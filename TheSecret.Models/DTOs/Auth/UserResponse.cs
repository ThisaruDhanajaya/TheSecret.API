namespace TheSecret.Models.DTOs.Auth;

public sealed record UserResponse(int Id, string FullName, string Email, string? PhoneNumber, string Role, DateOnly? DateOfBirth = null);
