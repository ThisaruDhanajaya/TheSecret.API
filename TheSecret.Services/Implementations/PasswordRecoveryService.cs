using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheSecret.Data.Context;
using TheSecret.Models.Configuration;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;
using TheSecret.Utility.Responses;

namespace TheSecret.Services.Implementations;

public sealed class PasswordRecoveryService(ApplicationDbContext db, IDataProtectionProvider protection,
    IPasswordHasher<User> hasher, IPasswordResetEmailSender emailSender,
    IOptions<PasswordRecoverySettings> settings, TimeProvider clock)
{
    private readonly IDataProtector protector = protection.CreateProtector("TheSecret.CustomerPasswordReset.v1");
    private sealed record ResetGrant(int UserId, string Stamp, DateTimeOffset ExpiresAt);
    public static string PasswordStamp(string passwordHash) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)));

    public string? CurrentStamp(int userId) => db.Users.AsNoTracking().Where(u => u.Id == userId && u.IsActive)
        .Select(u => u.PasswordHash).AsEnumerable().Select(PasswordStamp).SingleOrDefault();

    public async Task<bool> HasCurrentStampAsync(int userId, string? stamp)
    {
        var hash = await db.Users.AsNoTracking().Where(u => u.Id == userId && u.IsActive).Select(u => u.PasswordHash).SingleOrDefaultAsync();
        return hash is not null && stamp is not null && PasswordStamp(hash) == stamp;
    }

    public async Task RequestAsync(string email, CancellationToken cancellationToken = default)
    {
        if (!emailSender.IsConfigured || !Uri.TryCreate(settings.Value.CustomerAppUrl, UriKind.Absolute, out var appUrl)
            || !(appUrl.Scheme == "https" || (appUrl.Scheme == "http" && appUrl.IsLoopback))
            || !string.IsNullOrEmpty(appUrl.UserInfo) || !string.IsNullOrEmpty(appUrl.Query) || !string.IsNullOrEmpty(appUrl.Fragment))
            throw new ApiException(503, "Password recovery is temporarily unavailable.");
        var normalized = AuthService.NormalizeEmail(email);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => EF.Property<string>(u, "NormalizedEmail") == normalized
            && u.Role == "Customer" && u.IsActive, cancellationToken);
        if (user is null) return;
        var token = protector.Protect(JsonSerializer.Serialize(new ResetGrant(user.Id, PasswordStamp(user.PasswordHash), clock.GetUtcNow().AddMinutes(30))));
        var link = $"{appUrl.AbsoluteUri.TrimEnd('/')}/reset-password?token={Uri.EscapeDataString(token)}";
        try { await emailSender.SendAsync(user.Email, link, cancellationToken); }
        catch (Exception error) when (error is System.Net.Mail.SmtpException or InvalidOperationException or ArgumentException or OperationCanceledException)
        {
            // The public response must not reveal whether this address exists or
            // leak an SMTP error. No reset token is logged or returned to clients.
        }
    }

    public async Task ResetAsync(string token, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(password) || password.Length is < 12 or > 128)
            throw ApiException.Invalid("Use between 12 and 128 characters for your password.");
        ResetGrant? grant;
        try { grant = JsonSerializer.Deserialize<ResetGrant>(protector.Unprotect(token)); }
        catch (Exception error) when (error is CryptographicException or JsonException or ArgumentException)
        { throw InvalidLink(); }
        if (grant is null || grant.ExpiresAt <= clock.GetUtcNow()) throw InvalidLink();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == grant.UserId && u.Role == "Customer" && u.IsActive, cancellationToken);
        if (user is null || PasswordStamp(user.PasswordHash) != grant.Stamp) throw InvalidLink();
        var hash = hasher.HashPassword(user, password);
        // Compare-and-swap makes redemption single-use, even for parallel requests.
        var updated = await db.Users.Where(u => u.Id == user.Id && u.PasswordHash == user.PasswordHash && u.IsActive && u.Role == "Customer")
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.PasswordHash, hash), cancellationToken);
        if (updated != 1) throw InvalidLink();
    }

    private static ApiException InvalidLink() => ApiException.Invalid("This password reset link is invalid or has expired. Please request a new link.");
}
