using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using TheSecret.Models.Configuration;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class JwtTokenService(JwtSettings settings, IAuthService authService, PasswordRecoveryService recovery)
{
    public TokenResponse CreateToken(UserResponse user)
    {
        var now = DateTime.UtcNow;
        var expiresAt = now.AddMinutes(settings.ExpirationMinutes);
        var userId = user.Id.ToString(CultureInfo.InvariantCulture);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new Claim(JwtRegisteredClaimNames.Iat, new DateTimeOffset(now).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim("name", user.FullName),
            new Claim("email", user.Email),
            new Claim("role", user.Role),
            new Claim("session_version", authService.SessionVersion),
            new Claim("password_stamp", recovery.CurrentStamp(user.Id)!)
        };
        var token = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey)),
                SecurityAlgorithms.HmacSha256));

        return new(new JwtSecurityTokenHandler().WriteToken(token), expiresAt, user);
    }
}
