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
using TheSecret.API.Controllers.Admin;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using Xunit;

namespace TheSecret.Tests;

public sealed class StaffAccountTests
{
    [Fact]
    public async Task OnlyAdminsCanCreateAndManageStaffWithoutEscalatingRolesOrExposingPasswords()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)).Options;
        await using (var seed = new ApplicationDbContext(options))
        {
            seed.Users.Add(new User {Id = 1, FullName = "Operator", Email = "operator@example.test", Role = "Admin", PasswordHash = "seed"});
            await seed.SaveChangesAsync();
        }
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddScoped(_ => new ApplicationDbContext(options));
        builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        builder.Services.AddAuthentication("StaffTest").AddScheme<AuthenticationSchemeOptions, StaffTestAuth>("StaffTest", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddControllers().AddApplicationPart(typeof(StaffController).Assembly);
        await using var app = builder.Build();
        app.UseAuthentication(); app.UseAuthorization(); app.MapControllers();
        await app.StartAsync();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null, string? role = "Admin")
            {
                using var request = new HttpRequestMessage(method, path);
                if (role is not null) request.Headers.Add("Test-Role", role);
                if (body is not null) request.Content = JsonContent.Create(body);
                return await http.SendAsync(request);
            }
            var payload = new { fullName = " New Staff ", email = "staff@example.test", password = " staff password ", role = "Staff" };
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/admin/staff", role: null)).StatusCode);
            foreach (var role in new[] { "Customer", "Staff", "Vendor" })
            {
                Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/api/admin/staff", role: role)).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, "/api/admin/staff", payload, role)).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Patch, "/api/admin/staff/1/status", new { isActive = false }, role)).StatusCode);
            }
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/api/admin/staff", new { fullName = " ", email = "bad", password = "short" })).StatusCode);
            var created = await Send(HttpMethod.Post, "/api/admin/staff", payload);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Assert.True(created.Headers.CacheControl?.NoStore);
            var json = await created.Content.ReadAsStringAsync();
            Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
            await using var db = new ApplicationDbContext(options);
            var user = await db.Users.SingleAsync(u => u.Email == "staff@example.test");
            Assert.Equal("Staff", user.Role); Assert.Equal("New Staff", user.FullName);
            Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, payload.password));
            // SQL Server computes this column; populate the shadow property for the in-memory fixture.
            db.Entry(user).Property("NormalizedEmail").CurrentValue = user.Email.ToUpperInvariant();
            await db.SaveChangesAsync();
            Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, "/api/admin/staff", new { fullName = "Other", email = "STAFF@example.test", password = payload.password })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Patch, $"/api/admin/staff/{user.Id}/status", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Patch, $"/api/admin/staff/{user.Id}/status", new { isActive = false })).StatusCode);
            await using var fresh = new ApplicationDbContext(options);
            Assert.Null(new AuthService(fresh, new PasswordHasher<User>(), new AuthSession()).GetById(user.Id));
            var directory = await (await Send(HttpMethod.Get, "/api/admin/staff")).Content.ReadAsStringAsync();
            Assert.DoesNotContain("password", directory, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("\"isActive\":false", directory);
            Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Patch, $"/api/admin/staff/{user.Id}/status", new { isActive = true })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Patch, "/api/admin/staff/999/status", new { isActive = false })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Patch, "/api/admin/staff/1/status", new {isActive = false})).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Patch, "/api/admin/staff/1/role", new {role = "Staff"})).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Patch, $"/api/admin/staff/{user.Id}/role", new {role = "Admin"}, "Staff")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Patch, $"/api/admin/staff/{user.Id}/role", new {role = "Admin"})).StatusCode);
            await using var promoted = new ApplicationDbContext(options);
            Assert.Equal("Admin", (await promoted.Users.SingleAsync(u => u.Id == user.Id)).Role);
        }
        finally { await app.StopAsync(); }
    }
}

public sealed class StaffTestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var role = Request.Headers["Test-Role"].ToString();
        if (string.IsNullOrEmpty(role)) return Task.FromResult(AuthenticateResult.NoResult());
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "1"), new Claim(ClaimTypes.Role, role)], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}
