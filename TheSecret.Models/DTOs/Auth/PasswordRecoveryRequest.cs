using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Auth;

public sealed class ForgotPasswordRequest
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; init; } = "";
}

public sealed class ResetPasswordRequest
{
    [Required, StringLength(4096)]
    public string Token { get; init; } = "";

    [Required, StringLength(128, MinimumLength = 12)]
    public string Password { get; init; } = "";
}
