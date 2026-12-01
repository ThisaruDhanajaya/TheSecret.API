using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.Entities;

var root = new DirectoryInfo(TestPaths.RepositoryRoot);
var database = "TheSecret_AuthChecks_" + Guid.NewGuid().ToString("N");
var connection = $@"Server=localhost\SQLEXPRESS;Database={database};Trusted_Connection=True;TrustServerCertificate=True";
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
var port = ((IPEndPoint)listener.LocalEndpoint).Port;
listener.Stop();
var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
var adminEmail = "admin@example.test";
var email = "Persistent.Customer@example.test";
var hasher = new PasswordHasher<User>();
var checks = 0;
Process? api = null;
Task<string>? stdout = null, stderr = null;
using var client = new HttpClient(new HttpClientHandler { UseCookies = false, UseProxy = false })
{ BaseAddress = new($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(15) };
using var cookieClient = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = client.BaseAddress };

try
{
    // Upgrade an existing populated schema, as well as testing new registrations.
    var migrations = db.Database.GetMigrations().ToArray();
    await db.GetService<IMigrator>().MigrateAsync(migrations[^2]);
    var legacy = new User { FullName = "Existing Customer", Email = "existing@example.test" };
    legacy.PasswordHash = hasher.HashPassword(legacy, password);
    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO Users (FullName, Email, PhoneNumber, PasswordHash, Role, IsActive, CreatedAt) VALUES ({legacy.FullName}, {legacy.Email}, NULL, {legacy.PasswordHash}, 'Customer', 1, {DateTime.UtcNow})");
    await db.Database.MigrateAsync();
    Check(await db.Users.CountAsync() == 1, "migration preserves existing users");
    await Start(adminEmail);
    await Status(client, "api/auth/token", new { email = legacy.Email.ToUpperInvariant(), password }, HttpStatusCode.OK, "existing account logs in after migration");

    using var registered = await client.PostAsJsonAsync("api/auth/register", new { fullName = "Persistent Customer", email, phoneNumber = "0771234567", password, role = "Admin" });
    Check(registered.StatusCode == HttpStatusCode.Created, "registration returns 201");
    var identity = (await registered.Content.ReadFromJsonAsync<UserResponse>())!;
    Check(identity.Role == "Customer", "public registration cannot grant Admin");
    var saved = await db.Users.AsNoTracking().SingleAsync(user => user.Id == identity.Id);
    Check(saved.Email == email && saved.PhoneNumber == "0771234567" && saved.IsActive, "registration writes SQL user fields");
    Check(saved.PasswordHash != password && hasher.VerifyHashedPassword(saved, saved.PasswordHash, password) != PasswordVerificationResult.Failed, "SQL stores a valid password hash");
    Check(!(await registered.Content.ReadAsStringAsync()).Contains("password", StringComparison.OrdinalIgnoreCase), "registration response excludes password data");
    await Status(client, "api/auth/register", new { fullName = "Duplicate", email = email.ToUpperInvariant(), password }, HttpStatusCode.Conflict, "case-insensitive duplicate returns 409");
    await Status(client, "api/auth/token", new { email, password = "IncorrectPassword123!" }, HttpStatusCode.Unauthorized, "wrong password returns 401");
    await Status(client, "api/auth/register", new { fullName = "Too Long", email = "long@example.test", phoneNumber = new string('1', 21), password }, HttpStatusCode.BadRequest, "oversized phone is rejected before SQL");

    var raceResponses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => client.PostAsJsonAsync("api/auth/register", new { fullName = "Concurrent", email = "race@example.test", password })));
    Check(raceResponses.Count(response => response.StatusCode == HttpStatusCode.Created) == 1 && raceResponses.Count(response => response.StatusCode == HttpStatusCode.Conflict) == 5, "concurrent registrations create exactly one account");
    foreach (var response in raceResponses) response.Dispose();
    Check(await db.Users.CountAsync(user => user.Email == "race@example.test") == 1, "unique email enforced in SQL");

    var token = await Token(email.ToLowerInvariant());
    await Get("api/auth/me", token.AccessToken, HttpStatusCode.OK, "JWT resolves persisted user across requests");
    await Get("api/admin/dashboard/summary", token.AccessToken, HttpStatusCode.Forbidden, "Customer cannot access Admin dashboard");
    var adminToken = await Token(adminEmail);
    await Get("api/admin/dashboard/summary", adminToken.AccessToken, HttpStatusCode.OK, "provisioned SQL Admin authorizes dashboard");
    await Status(cookieClient, "api/auth/login", new { email, password }, HttpStatusCode.OK, "cookie login succeeds");
    using (var me = await cookieClient.GetAsync("api/auth/me")) Check(me.StatusCode == HttpStatusCode.OK, "cookie resolves persisted user across requests");

    await Stop();
    await Start(adminEmail);
    Check(await db.Users.CountAsync(user => user.Email == adminEmail) == 1, "restart does not duplicate provisioned Admin");
    var restarted = await Token(email);
    Check(restarted.User.Id == identity.Id, "restart preserves account ID and password login");
    await Get("api/auth/me", token.AccessToken, HttpStatusCode.Unauthorized, "old JWT session is invalidated on restart");
    using (var oldCookie = await cookieClient.GetAsync("api/auth/me")) Check(oldCookie.StatusCode == HttpStatusCode.Unauthorized, "old cookie session is invalidated on restart");
    await Get("api/auth/me", restarted.AccessToken, HttpStatusCode.OK, "new JWT authenticates after restart");

    await db.Users.Where(user => user.Id == identity.Id).ExecuteUpdateAsync(update => update.SetProperty(user => user.IsActive, false));
    await Status(client, "api/auth/token", new { email, password }, HttpStatusCode.Unauthorized, "inactive SQL user cannot log in");
    await Get("api/auth/me", restarted.AccessToken, HttpStatusCode.Unauthorized, "deactivation invalidates existing JWT");
    await db.Users.Where(user => user.Id == identity.Id).ExecuteUpdateAsync(update => update.SetProperty(user => user.IsActive, true));

    await Stop();
    await Start(null);
    Check((await Token(adminEmail)).User.Role == "Admin", "persisted Admin can log in without provisioning environment");
    Check((await Token(email)).User.Id == identity.Id, "persisted Customer survives another restart");
    await Stop();
    await Start(email, expectFailure: true);
    Check((await db.Users.AsNoTracking().SingleAsync(user => user.Id == identity.Id)).Role == "Customer", "provisioning never promotes an existing Customer");
    Console.WriteLine($"Passed {checks} SQL authentication persistence checks.");
}
finally
{
    await Stop();
    await db.Database.EnsureDeletedAsync();
    Console.WriteLine("Removed isolated authentication test database; TheSecretDB was not modified by these checks.");
}

void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAILED: " + name);
    checks++;
    Console.WriteLine("PASS: " + name);
}
async Task Status(HttpClient http, string path, object body, HttpStatusCode expected, string name)
{
    using var response = await http.PostAsJsonAsync(path, body);
    Check(response.StatusCode == expected, name + $" (HTTP {(int)response.StatusCode})");
}
async Task<TokenResponse> Token(string address)
{
    using var response = await client.PostAsJsonAsync("api/auth/token", new { email = address, password });
    if (response.StatusCode != HttpStatusCode.OK) throw new Exception("Token login failed: " + response.StatusCode);
    return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
}
async Task Get(string path, string token, HttpStatusCode expected, string name)
{
    using var request = new HttpRequestMessage(HttpMethod.Get, path);
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    using var response = await client.SendAsync(request);
    Check(response.StatusCode == expected, name);
}
async Task Start(string? provisionEmail, bool expectFailure = false)
{
    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = TestPaths.ApiRoot, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    start.ArgumentList.Add(TestPaths.ApiAssembly);
    start.ArgumentList.Add("--urls"); start.ArgumentList.Add(client.BaseAddress!.ToString());
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    start.Environment["ConnectionStrings__DefaultConnection"] = connection;
    start.Environment["Jwt__SigningKey"] = signingKey;
    start.Environment["Auth__Admin__Email"] = provisionEmail ?? "";
    start.Environment["Auth__Admin__Password"] = provisionEmail is null ? "" : password;
    start.Environment["Logging__LogLevel__Default"] = "Warning";
    api = Process.Start(start) ?? throw new Exception("Could not start API.");
    stdout = api.StandardOutput.ReadToEndAsync(); stderr = api.StandardError.ReadToEndAsync();
    for (var attempt = 0; attempt < 150; attempt++)
    {
        if (api.HasExited)
        {
            if (expectFailure)
            {
                Check((await stdout + await stderr).Contains("existing customers are never promoted automatically"), "Admin provisioning refuses a Customer email");
                return;
            }
            throw new Exception("API exited: " + await stdout + await stderr);
        }
        try
        {
            using var ready = await client.GetAsync("openapi/v1.json");
            if (ready.IsSuccessStatusCode)
            {
                if (expectFailure) throw new Exception("Customer provisioning unexpectedly succeeded.");
                return;
            }
        }
        catch (HttpRequestException) { }
        await Task.Delay(100);
    }
    throw new Exception("API did not become ready.");
}
async Task Stop()
{
    if (api is null) return;
    if (!api.HasExited) api.Kill(entireProcessTree: true);
    await api.WaitForExitAsync();
    if (stdout is not null) await stdout;
    if (stderr is not null) await stderr;
    api.Dispose(); api = null;
}
