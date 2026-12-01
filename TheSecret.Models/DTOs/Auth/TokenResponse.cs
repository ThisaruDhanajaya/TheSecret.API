namespace TheSecret.Models.DTOs.Auth;

public sealed record TokenResponse(string AccessToken, DateTime ExpiresAt, UserResponse User, string TokenType = "Bearer");
