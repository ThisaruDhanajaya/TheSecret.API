using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

// Runs when the host starts, not while EF tools construct the design-time host.
public sealed class AdminUserInitializer(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var email = configuration["Auth:Admin:Email"];
        var password = configuration["Auth:Admin:Password"];
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(email)
            || email.Trim().Length > 254
            || !new EmailAddressAttribute().IsValid(email.Trim())
            || string.IsNullOrWhiteSpace(password)
            || password.Length is < 8 or > 128)
        {
            throw new InvalidOperationException(
                "Configure Auth:Admin:Email with a valid email and Auth:Admin:Password with 8 to 128 characters.");
        }

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var normalizedEmail = AuthService.NormalizeEmail(email);
        var existing = await db.Users.AsNoTracking().SingleOrDefaultAsync(user =>
            EF.Property<string>(user, "NormalizedEmail") == normalizedEmail, cancellationToken);
        if (existing is not null)
        {
            EnsureAdmin(existing);
            return;
        }

        var admin = new User { FullName = "Administrator", Email = email.Trim(), Role = "Admin" };
        admin.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>()
            .HashPassword(admin, password);
        db.Users.Add(admin);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (AuthService.IsDuplicateEmail(exception))
        {
            // Another host may have provisioned the same account concurrently.
            db.Entry(admin).State = EntityState.Detached;
            existing = await db.Users.AsNoTracking().SingleAsync(user =>
                EF.Property<string>(user, "NormalizedEmail") == normalizedEmail, cancellationToken);
            EnsureAdmin(existing);
        }
    }

    private static void EnsureAdmin(User user)
    {
        if (user.Role != "Admin")
        {
            throw new InvalidOperationException(
                "Auth:Admin:Email belongs to a non-Admin account. Choose a separate provisioning email; existing customers are never promoted automatically.");
        }
        // Existing passwords and activation status are preserved across restarts.
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
