using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using Xunit;

namespace TheSecret.Tests;

public sealed class CompatibilityTests
{
    private static string Baseline(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Baselines", name));
    private static string Normalize(string text) => text.Replace("\r\n", "\n").Trim();

    [Fact]
    public void ExistingSqlSchemaAndHistoricalMigrationsRemainCompatible()
    {
        // Generate SQL only. Never connect to or migrate an application database.
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=unused;Database=CompatibilityOnly;Integrated Security=True;TrustServerCertificate=True").Options);
        // Compare columns/constraints and exact reviewed additions; never connect to SQL.
        var schema = Normalize(db.Database.GenerateCreateScript());
        ReviewedCompatibility.AssertSchema(Baseline("schema.sql"), schema);
        // The deliberately reset source assembly cannot regenerate historical targets.
        // Preserve the production inventory separately, without rewriting any DB history.
        var inventory = JsonNode.Parse(ReviewedCompatibility.Reviewed("MigrationInventory.json"))!;
        var production = inventory["Production"]!.AsArray().Select(r => r!["MigrationId"]!.GetValue<string>()).ToArray();
        Assert.Equal(48, production.Length);
        Assert.Equal(48, production.Distinct().Count());
        foreach (var migration in Normalize(Baseline("migrations.txt")).Split('\n')) Assert.Contains(migration, production);
        foreach (var migration in inventory["HistoricalGit"]!.AsArray())
        {
            var row = Assert.Single(inventory["Production"]!.AsArray(), r => r!["MigrationId"]!.GetValue<string>() == migration!["MigrationId"]!.GetValue<string>());
            Assert.Equal(migration!["DesignerProductVersion"]!.GetValue<string>(), row!["ProductVersion"]!.GetValue<string>());
        }
        var known = inventory["HistoricalGit"]!.AsArray().Select(r => r!["MigrationId"]!.GetValue<string>())
            .Concat(inventory["CurrentAssembly"]!.AsArray().Select(r => r!.GetValue<string>()))
            .Concat(inventory["MissingHistoricalSource"]!.AsArray().Select(r => r!.GetValue<string>())).ToHashSet();
        Assert.True(known.SetEquals(production));
        Assert.Equal(inventory["CurrentAssembly"]!.AsArray().Select(r => r!.GetValue<string>()), db.Database.GetMigrations());
        Assert.Empty(db.Database.GetMigrations().Except(production));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal("TheSecret.Data", db.GetService<IMigrationsAssembly>().Assembly.GetName().Name);
        Assert.NotNull(db.GetService<IMigrationsAssembly>().ModelSnapshot);
    }

    [Fact]
    public void ExistingIdentityPasswordHashingBehaviorIsPreserved()
    {
        var user = new User { Email = "compatibility@example.test" };
        var hasher = new PasswordHasher<User>();
        var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var hash = hasher.HashPassword(user, password);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, hash, password));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, hash, password + "wrong"));
    }

    [Fact]
    public async Task ExistingOpenApiContractsAndAnonymousAuthorizationRemainCompatible()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start(); var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
        var start = TestPaths.StartDotnet(TestPaths.ApiAssembly);
        start.WorkingDirectory = TestPaths.ApiRoot;
        start.ArgumentList.Add("--urls"); start.ArgumentList.Add($"http://127.0.0.1:{port}");
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        start.Environment["Jwt__SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        start.Environment["Auth__Admin__Email"] = "";
        start.Environment["Auth__Admin__Password"] = "";
        start.Environment["ConnectionStrings__DefaultConnection"] = "Server=unused;Database=CompatibilityOnly;Integrated Security=True;TrustServerCertificate=True";
        using var api = Process.Start(start)!;
        var stdout = api.StandardOutput.ReadToEndAsync();
        var stderr = api.StandardError.ReadToEndAsync();
        try
        {
            using var client = new HttpClient(new HttpClientHandler { UseProxy = false, UseCookies = false })
            {
                BaseAddress = new Uri($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(15)
            };
            string? actual = null;
            for (var attempt = 0; attempt < 30; attempt++)
            {
                Assert.False(api.HasExited, "Isolated API exited before serving requests.");
                try { actual = await client.GetStringAsync("openapi/v1.json"); break; }
                catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
                { await Task.Delay(100); }
            }
            Assert.NotNull(actual);
            var original = JsonNode.Parse(Baseline("openapi.json"))!;
            var current = JsonNode.Parse(actual)!;
            ReviewedCompatibility.AssertOpenApi(original, current);
            using var anonymous = await client.GetAsync("api/admin/dashboard/summary");
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            using var anonymousReviews = await client.GetAsync("api/admin/reviews");
            Assert.Equal(HttpStatusCode.Unauthorized, anonymousReviews.StatusCode);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-token");
            using var invalid = await client.GetAsync("api/admin/dashboard/summary");
            Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
            using var invalidReviews = await client.GetAsync("api/admin/reviews");
            Assert.Equal(HttpStatusCode.Unauthorized, invalidReviews.StatusCode);
        }
        finally
        {
            if (!api.HasExited) api.Kill(entireProcessTree: true);
            await api.WaitForExitAsync();
            await Task.WhenAll(stdout, stderr);
        }
    }
}
