using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using TheSecret.Services.Interfaces;
using TheSecret.Utility.Responses;
using Xunit;

namespace TheSecret.Tests;

public sealed class PasswordRecoveryTests(PaymentSqlFixture fixture) : IClassFixture<PaymentSqlFixture>
{
    private sealed class ResetMail : IPasswordResetEmailSender
    {
        public bool IsConfigured { get; set; } = true;
        public List<(string Email, string Link)> Messages { get; } = [];
        public Task SendAsync(string email, string resetLink, CancellationToken cancellationToken)
        { Messages.Add((email, resetLink)); return Task.CompletedTask; }
        public string Token => Uri.UnescapeDataString(new Uri(Messages.Last().Link).Query["?token=".Length..]);
    }
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private static PasswordRecoveryService Service(TheSecret.Data.Context.ApplicationDbContext db, ResetMail mail, TestClock clock,
        IDataProtectionProvider protection) => new(db, protection, new PasswordHasher<User>(), mail,
        Options.Create(new PasswordRecoverySettings { CustomerAppUrl = "https://store.example.test" }), clock);
    private static async Task<User> AddUser(TheSecret.Data.Context.ApplicationDbContext db, string role = "Customer")
    {
        var user = new User { FullName = "Recovery customer", Email = $"{Guid.NewGuid():N}@recovery.test", Role = role };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, "Original-password-123");
        db.Users.Add(user); await db.SaveChangesAsync(); return user;
    }

    [Fact]
    public async Task ResetLinkIsSingleUseAndInvalidatesPasswordAndSessionStamp()
    {
        await using var db = fixture.Open(); var user = await AddUser(db);
        var mail = new ResetMail(); var clock = new TestClock();
        var service = Service(db, mail, clock, new EphemeralDataProtectionProvider());
        var stamp = service.CurrentStamp(user.Id);
        await service.RequestAsync($" {user.Email.ToUpperInvariant()} ");
        Assert.Single(mail.Messages); Assert.StartsWith("https://store.example.test/reset-password?token=", mail.Messages[0].Link);
        await service.ResetAsync(mail.Token, "New-password-456789");
        Assert.False(await service.HasCurrentStampAsync(user.Id, stamp));
        db.ChangeTracker.Clear();
        var auth = new AuthService(db, new PasswordHasher<User>(), new AuthSession());
        Assert.Null(auth.Login(new LoginRequest { Email = user.Email, Password = "Original-password-123" }));
        Assert.NotNull(auth.Login(new LoginRequest { Email = user.Email, Password = "New-password-456789" }));
        await Assert.ThrowsAsync<ApiException>(() => service.ResetAsync(mail.Token, "Another-password-123"));
        Assert.False(await db.EmailLogs.AnyAsync(e => e.RecipientEmail == user.Email));
    }
    [Fact]
    public async Task ExpiredTamperedAndMissingTokensDoNotChangePassword()
    {
        await using var db = fixture.Open(); var user = await AddUser(db); var mail = new ResetMail(); var clock = new TestClock();
        var service = Service(db, mail, clock, new EphemeralDataProtectionProvider());
        await service.RequestAsync(user.Email); var stamp = service.CurrentStamp(user.Id);
        await Assert.ThrowsAsync<ApiException>(() => service.ResetAsync("invalid-token", "New-password-123456"));
        clock.Now = clock.Now.AddMinutes(31);
        await Assert.ThrowsAsync<ApiException>(() => service.ResetAsync(mail.Token, "New-password-123456"));
        Assert.True(await service.HasCurrentStampAsync(user.Id, stamp));
    }
    [Fact]
    public async Task RecoveryDoesNotSendLinksForMissingInactiveOrAdminAccounts()
    {
        await using var db = fixture.Open(); var admin = await AddUser(db, "Admin"); var inactive = await AddUser(db);
        inactive.IsActive = false; await db.SaveChangesAsync();
        var mail = new ResetMail(); var service = Service(db, mail, new TestClock(), new EphemeralDataProtectionProvider());
        await service.RequestAsync("missing@recovery.test"); await service.RequestAsync(admin.Email); await service.RequestAsync(inactive.Email);
        Assert.Empty(mail.Messages);
    }
    [Fact]
    public async Task MissingEmailConfigurationFailsForAllAddressesWithoutExposingAccountExistence()
    {
        await using var db = fixture.Open(); var user = await AddUser(db); var mail = new ResetMail { IsConfigured = false };
        var service = Service(db, mail, new TestClock(), new EphemeralDataProtectionProvider());
        var existing = await Assert.ThrowsAsync<ApiException>(() => service.RequestAsync(user.Email));
        var missing = await Assert.ThrowsAsync<ApiException>(() => service.RequestAsync("missing@recovery.test"));
        Assert.Equal(503, existing.StatusCode); Assert.Equal(existing.Message, missing.Message); Assert.Empty(mail.Messages);
    }
    [Fact]
    public async Task ParallelRedemptionAllowsOnlyOnePasswordChange()
    {
        await using var db = fixture.Open(); var user = await AddUser(db); var mail = new ResetMail(); var clock = new TestClock();
        var protection = new EphemeralDataProtectionProvider(); var service = Service(db, mail, clock, protection);
        await service.RequestAsync(user.Email);
        await using var other = fixture.Open(); var second = Service(other, new ResetMail(), clock, protection);
        async Task<bool> Redeem(PasswordRecoveryService instance)
        { try { await instance.ResetAsync(mail.Token, "Parallel-password-123"); return true; } catch (ApiException) { return false; } }
        var results = await Task.WhenAll(Redeem(service), Redeem(second));
        Assert.Single(results, success => success);
    }
}
