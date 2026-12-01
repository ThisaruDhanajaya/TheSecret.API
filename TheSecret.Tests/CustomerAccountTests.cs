using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.DTOs.Returns;
using TheSecret.Models.DTOs.Users;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using TheSecret.Services.Interfaces;
using Xunit;

namespace TheSecret.Tests;

public sealed class CustomerAccountTests
{
    [Fact]
    public async Task HttpEndpointsValidateProfilesAndIsolateReturnOwnership()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using (var db = new ApplicationDbContext(options))
        {
            db.Users.AddRange(User(1), User(2), User(3, "Admin"));
            db.Orders.AddRange(Order(11, 1), Order(12, 2), Order(13, 1, "Preparing"));
            await db.SaveChangesAsync();
        }
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddScoped(_ => new ApplicationDbContext(options));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<AuthSession>();
        builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        builder.Services.AddScoped<IAuthService, AuthService>();
        builder.Services.AddScoped<CustomerAccountService>();
        builder.Services.AddAuthentication("AccountTest").AddScheme<AuthenticationSchemeOptions, AccountTestAuth>("AccountTest", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddControllers().AddApplicationPart(typeof(UsersController).Assembly);
        await using var app = builder.Build();
        app.UseAuthentication(); app.UseAuthorization(); app.MapControllers();
        await app.StartAsync();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            async Task<HttpResponseMessage> Send(HttpMethod method, string url, object? body = null, int? user = 1)
            {
                using var request = new HttpRequestMessage(method, url);
                if (user.HasValue) request.Headers.Add("Test-User", user.Value.ToString());
                if (body is not null) request.Content = JsonContent.Create(body);
                return await http.SendAsync(request);
            }
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Put, "/api/users/me", new { fullName = "Updated" }, null)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/returns", user: null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, "/api/users/me", new { fullName = "Updated" }, 3)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/api/returns", user: 3)).StatusCode);
            var updated = await Send(HttpMethod.Put, "/api/users/me", new { fullName = " Updated Name ", phoneNumber = "0771234567", dateOfBirth = "1995-04-12", role = "Admin", email = "changed@example.test", id = 2 });
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
            var profile = (await updated.Content.ReadFromJsonAsync<UserResponse>())!;
            Assert.Equal("Updated Name", profile.FullName); Assert.Equal("Customer", profile.Role);
            Assert.Equal("user1@example.test", profile.Email); Assert.Equal(1, profile.Id);
            Assert.Equal(new DateOnly(1995, 4, 12), profile.DateOfBirth);
            Assert.True(updated.Headers.CacheControl?.NoStore);
            var restored = await (await Send(HttpMethod.Get, "/api/users/me")).Content.ReadFromJsonAsync<UserProfileResponse>();
            Assert.Equal(profile.DateOfBirth, restored!.DateOfBirth);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, "/api/users/me", new { fullName = " " })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, "/api/users/me", new { fullName = "Name", phoneNumber = "invalid" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, "/api/users/me", new { fullName = "Name", dateOfBirth = "2999-01-01" })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, "/api/returns", new { orderId = 12, reason = "The gift arrived damaged." })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/api/returns", new { orderId = 13, reason = "The gift arrived damaged." })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/api/returns", new { orderId = 11, reason = "   " })).StatusCode);
            var created = await Send(HttpMethod.Post, "/api/returns", new { orderId = 11, reason = " The gift arrived damaged. ", userId = 2, status = "Approved" });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var record = (await created.Content.ReadFromJsonAsync<CustomerReturnResponse>())!;
            Assert.Equal("Submitted", record.Status); Assert.Equal("The gift arrived damaged.", record.Reason);
            Assert.NotNull(created.Headers.Location);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/returns/{record.Id}", user: 2)).StatusCode);
            Assert.Empty((await (await Send(HttpMethod.Get, "/api/returns", user: 2)).Content.ReadFromJsonAsync<CustomerReturnResponse[]>())!);
            var own = (await (await Send(HttpMethod.Get, "/api/returns")).Content.ReadFromJsonAsync<CustomerReturnResponse[]>())!;
            Assert.Single(own); Assert.Equal(record.Id, own[0].Id);
            Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, "/api/returns", new { orderId = 11, reason = "The gift arrived damaged." })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Get, "/api/returns?limit=101")).StatusCode);
            Assert.Empty((await (await Send(HttpMethod.Get, $"/api/returns?beforeId={record.Id}")).Content.ReadFromJsonAsync<CustomerReturnResponse[]>())!);
            await using var verification = new ApplicationDbContext(options);
            Assert.Equal("Customer 2", (await verification.Users.FindAsync(2))!.FullName);
            Assert.Equal("Delivered", (await verification.Orders.FindAsync(11))!.Status);
            Assert.Equal("Paid", (await verification.Orders.FindAsync(11))!.PaymentStatus);
        }
        finally { await app.StopAsync(); }
    }

    [Fact]
    public async Task SqlMigrationPersistsProfileAndPreventsDuplicateReturnRequests()
    {
        var name = "TheSecret_AccountChecks_" + Guid.NewGuid().ToString("N");
        var connection = $@"Server=(localdb)\MSSQLLocalDB;Database={name};Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options;
        await using var db = new ApplicationDbContext(options);
        try
        {
            await db.Database.MigrateAsync();
            var user = User(0); db.Users.Add(user); await db.SaveChangesAsync();
            var address = new Address { UserId = user.Id, RecipientName = "Customer", PhoneNumber = "0771234567", AddressLine1 = "Test address", City = "Colombo" };
            db.Addresses.Add(address); await db.SaveChangesAsync();
            var order = Order(0, user.Id); order.AddressId = address.Id;
            db.Orders.Add(order); await db.SaveChangesAsync();
            var service = new CustomerAccountService(db, TimeProvider.System);
            await service.UpdateProfileAsync(user.Id, new UpdateCustomerProfileRequest { FullName = "Saved Name", DateOfBirth = new(1990, 1, 2) });
            var record = await service.CreateReturnAsync(user.Id, new CreateCustomerReturnRequest { OrderId = order.Id, Reason = "The gift arrived damaged." });
            await using (var fresh = new ApplicationDbContext(options))
            {
                Assert.Equal(new DateOnly(1990, 1, 2), (await fresh.Users.FindAsync(user.Id))!.DateOfBirth);
                Assert.Equal("Saved Name", (await fresh.Users.FindAsync(user.Id))!.FullName);
                Assert.Single(await new CustomerAccountService(fresh, TimeProvider.System).ReturnsAsync(user.Id, null, 20));
                fresh.CustomerReturnRequests.Add(new() { UserId = user.Id, OrderId = order.Id, Reason = "Duplicate request", CreatedAt = DateTime.UtcNow });
                await Assert.ThrowsAsync<DbUpdateException>(() => fresh.SaveChangesAsync());
            }
            async Task<bool> ConcurrentCreate(int orderId)
            {
                await using var fresh = new ApplicationDbContext(options);
                try { await new CustomerAccountService(fresh, TimeProvider.System).CreateReturnAsync(user.Id, new() { OrderId = orderId, Reason = "Concurrent return request" }); return true; }
                catch (InvalidOperationException) { return false; }
            }
            var second = Order(0, user.Id); second.AddressId = address.Id;
            db.Orders.Add(second); await db.SaveChangesAsync();
            Assert.Equal(1, (await Task.WhenAll(ConcurrentCreate(second.Id), ConcurrentCreate(second.Id))).Count(success => success));
        }
        finally
        {
            if (!name.StartsWith("TheSecret_AccountChecks_") || name.Length != "TheSecret_AccountChecks_".Length + 32) throw new InvalidOperationException("Unexpected test database name");
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static User User(int id, string role = "Customer") => new() { Id = id, FullName = "Customer " + id, Email = $"user{id}@example.test", PasswordHash = "test-fixture", Role = role };
    private static Order Order(int id, int user, string status = "Delivered") => new() { Id = id, UserId = user, SessionVersion = "account-test", Status = status, PaymentStatus = "Paid", AddressId = 1 };
}

public sealed class AccountTestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!int.TryParse(Request.Headers["Test-User"], out var id) || id is < 1 or > 3) return Task.FromResult(AuthenticateResult.NoResult());
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Role, id == 3 ? "Admin" : "Customer")], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}
