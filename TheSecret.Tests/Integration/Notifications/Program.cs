using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.DTOs.Notifications;
using TheSecret.Services.Interfaces;
using TheSecret.Services.Implementations;

var connection = $@"Server=(localdb)\MSSQLLocalDB;Database=TheSecret_NotificationChecks_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
var checks = 0;
Process? api = null;
Task<string>? stdout = null;
Task<string>? stderr = null;
try
{
    await db.Database.MigrateAsync();
    var auth = new TestAuthService(Guid.NewGuid().ToString("N"), new(1, "Alice", "alice@example.test", null, "Customer"), new(2, "Bob", "bob@example.test", null, "Customer"));
    var service = new NotificationService(db, auth);
    Check((await service.GetAllAsync(1)).Count == 0 && await service.GetUnreadCountAsync(1) == 0, "empty inbox returns no notifications");
    await Throws<KeyNotFoundException>(() => service.CreateAsync(999, "Title", "Message"), "unknown recipients are rejected");
    await Throws<ArgumentException>(() => service.CreateAsync(1, " ", "Message"), "blank titles are rejected");
    await Throws<ArgumentException>(() => service.CreateAsync(1, "Title", new string('x', 2001)), "oversized messages are rejected");
    await Throws<ArgumentOutOfRangeException>(() => service.GetAllAsync(1, take: 101), "unbounded page sizes are rejected");
    await Throws<ArgumentOutOfRangeException>(() => service.GetAllAsync(1, skip: -1), "negative offsets are rejected");

    var first = await service.CreateAsync(1, " First ", " Message ");
    var second = await service.CreateAsync(1, "Second", "Message");
    var bob = await service.CreateAsync(2, "Bob", "Private");
    Check(first.Title == "First" && first.Message == "Message" && first.CreatedAt.Kind == DateTimeKind.Utc && !first.IsRead, "creation trims input and records an unread UTC notification");
    db.ChangeTracker.Clear();
    var tiedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    await db.Notifications.ExecuteUpdateAsync(setters => setters.SetProperty(notification => notification.CreatedAt, tiedDate));
    Check((await service.GetAllAsync(1, take: 1)).Single().Id == second.Id
        && (await service.GetAllAsync(1, skip: 1, take: 1)).Single().Id == first.Id, "pagination is deterministic for identical creation times");
    Check(await service.GetUnreadCountAsync(1) == 2 && await service.GetUnreadCountAsync(2) == 1, "unread counts are recipient-specific");
    Check(!await service.MarkAsReadAsync(first.Id, 2) && !await service.DeleteAsync(first.Id, 2), "another user cannot modify or delete a notification");
    Check(await service.MarkAsReadAsync(first.Id, 1), "owner marks notification as read");
    var read = (await service.GetAllAsync(1)).Single(notification => notification.Id == first.Id);
    Check(read.IsRead && read.ReadAt is { Kind: DateTimeKind.Utc }, "read status and UTC timestamp are persisted");
    Check(await service.MarkAsReadAsync(first.Id, 1)
        && (await service.GetAllAsync(1)).Single(notification => notification.Id == first.Id).ReadAt == read.ReadAt, "marking read again preserves the original timestamp");
    Check((await service.GetAllAsync(1, unreadOnly: true)).Single().Id == second.Id, "unread-only filter excludes read notifications");
    Check(await service.MarkAllAsReadAsync(1) == 1 && await service.MarkAllAsReadAsync(1) == 0
        && await service.GetUnreadCountAsync(2) == 1, "mark-all is idempotent and does not affect other users");
    Check(await service.DeleteAsync(first.Id, 1) && !await service.DeleteAsync(first.Id, 1), "deletion is persisted and missing records return false");
    auth.SessionVersion = Guid.NewGuid().ToString("N");
    Check((await service.GetAllAsync(1)).Count == 0 && await service.GetUnreadCountAsync(1) == 0
        && !await service.MarkAsReadAsync(second.Id, 1) && !await service.DeleteAsync(second.Id, 1), "reused user IDs cannot access notifications from an earlier registry");
    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();
    await Throws<OperationCanceledException>(() => service.CreateAsync(1, "Title", "Message", cancelled.Token), "creation honors cancellation");
    await Throws<OperationCanceledException>(() => service.GetAllAsync(1, cancellationToken: cancelled.Token), "listing honors cancellation");
    await Throws<OperationCanceledException>(() => service.GetUnreadCountAsync(1, cancelled.Token), "unread count honors cancellation");
    await Throws<OperationCanceledException>(() => service.MarkAsReadAsync(second.Id, 1, cancelled.Token), "mark-read honors cancellation");
    await Throws<OperationCanceledException>(() => service.MarkAllAsReadAsync(1, cancelled.Token), "mark-all honors cancellation");
    await Throws<OperationCanceledException>(() => service.DeleteAsync(second.Id, 1, cancelled.Token), "deletion honors cancellation");

    var apiRoot = FindApiRoot();
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    var signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    using var client = new HttpClient(new HttpClientHandler { UseCookies = false, UseProxy = false }) { BaseAddress = new($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(5) };
    await StartApi();
    foreach (var route in new[] { (HttpMethod.Get, ""), (HttpMethod.Get, "/unread-count"), (HttpMethod.Patch, "/1/read"), (HttpMethod.Patch, "/read-all"), (HttpMethod.Delete, "/1") })
    {
        using var response = await client.SendAsync(new HttpRequestMessage(route.Item1, "api/notifications" + route.Item2));
        Check(response.StatusCode == HttpStatusCode.Unauthorized, $"anonymous {route.Item1} {route.Item2} returns 401");
    }
    var aliceLogin = await RegisterAndLogin("http-alice@example.test");
    var bobLogin = await RegisterAndLogin("http-bob@example.test");
    var session = new JwtSecurityTokenHandler().ReadJwtToken(aliceLogin.AccessToken).Claims.Single(claim => claim.Type == "session_version").Value;
    var httpService = new NotificationService(db, new TestAuthService(session, aliceLogin.User, bobLogin.User));
    var aliceNote = await httpService.CreateAsync(aliceLogin.User.Id, "Alice inbox", "Private");
    var aliceOther = await httpService.CreateAsync(aliceLogin.User.Id, "Other", "Private");
    var bobNote = await httpService.CreateAsync(bobLogin.User.Id, "Bob inbox", "Private");
    client.DefaultRequestHeaders.Authorization = new("Bearer", aliceLogin.AccessToken);
    var inbox = await client.GetFromJsonAsync<NotificationResponse[]>("api/notifications");
    Check(inbox is { Length: 2 } && inbox.All(notification => notification.Id != bobNote.Id), "HTTP listing hides other users and earlier registries");
    using (var payload = JsonDocument.Parse(await client.GetStringAsync("api/notifications/unread-count")))
        Check(payload.RootElement.GetProperty("count").GetInt32() == 2, "HTTP unread count matches current recipient");
    using (var response = await client.PatchAsync($"api/notifications/{bobNote.Id}/read", null))
        Check(response.StatusCode == HttpStatusCode.NotFound, "cross-user mark-read returns 404");
    using (var response = await client.DeleteAsync($"api/notifications/{bobNote.Id}"))
        Check(response.StatusCode == HttpStatusCode.NotFound, "cross-user deletion returns 404");
    using (var response = await client.PatchAsync($"api/notifications/{aliceNote.Id}/read", null))
        Check(response.StatusCode == HttpStatusCode.NoContent, "owner mark-read returns 204");
    var unread = await client.GetFromJsonAsync<NotificationResponse[]>("api/notifications?unreadOnly=true&take=1");
    Check(unread is { Length: 1 } && unread[0].Id == aliceOther.Id, "HTTP unread filter and page size are applied");
    using (var response = await client.PatchAsync("api/notifications/read-all", null))
    {
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Check(response.StatusCode == HttpStatusCode.OK && payload.RootElement.GetProperty("updated").GetInt32() == 1, "HTTP mark-all updates only remaining unread records");
    }
    using (var response = await client.DeleteAsync($"api/notifications/{aliceNote.Id}"))
        Check(response.StatusCode == HttpStatusCode.NoContent, "owner deletion returns 204");
    foreach (var query in new[] { "?skip=-1", "?take=0", "?take=101", "?unreadOnly=invalid" })
    {
        using var response = await client.GetAsync("api/notifications" + query);
        Check(response.StatusCode == HttpStatusCode.BadRequest, $"invalid query {query} returns 400");
    }
    using (var response = await client.PostAsJsonAsync("api/notifications", new { userId = bobLogin.User.Id, title = "Spoofed", message = "Spoofed" }))
        Check(response.StatusCode == HttpStatusCode.MethodNotAllowed, "public notification creation is unavailable");
    client.DefaultRequestHeaders.Authorization = new("Bearer", bobLogin.AccessToken);
    Check((await client.GetFromJsonAsync<NotificationResponse[]>("api/notifications")) is [{ Id: var id, IsRead: false }] && id == bobNote.Id, "other user's notification remains unread and private");

    await StopApi();
    client.DefaultRequestHeaders.Authorization = null;
    await StartApi();
    var replacement = await RegisterAndLogin("replacement-user@example.test");
    Check(replacement.User.Id == aliceLogin.User.Id, "restart fixture reuses the same in-memory user ID");
    client.DefaultRequestHeaders.Authorization = new("Bearer", replacement.AccessToken);
    Check((await client.GetFromJsonAsync<NotificationResponse[]>("api/notifications")) is { Length: 0 }, "API restart does not expose the previous recipient's inbox");
    using (var response = await client.PatchAsync($"api/notifications/{aliceOther.Id}/read", null))
        Check(response.StatusCode == HttpStatusCode.NotFound, "reused ID cannot modify a previous registry's notification");
    Console.WriteLine($"Passed {checks} notification checks against an isolated SQL database.");

    async Task<TokenResponse> RegisterAndLogin(string email)
    {
        using var registered = await client.PostAsJsonAsync("api/auth/register", new { fullName = "Fixture", email, password });
        registered.EnsureSuccessStatusCode();
        using var token = await client.PostAsJsonAsync("api/auth/token", new { email, password });
        token.EnsureSuccessStatusCode();
        return (await token.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    async Task StartApi()
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = TestPaths.ApiRoot, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(TestPaths.ApiAssembly);
        start.ArgumentList.Add("--urls");
        start.ArgumentList.Add($"http://127.0.0.1:{port}");
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["ConnectionStrings__DefaultConnection"] = connection;
        start.Environment["Jwt__SigningKey"] = signingKey;
        start.Environment["Auth__Admin__Email"] = "";
        start.Environment["Auth__Admin__Password"] = "";
        api = Process.Start(start) ?? throw new Exception("Could not start API.");
        stdout = api.StandardOutput.ReadToEndAsync();
        stderr = api.StandardError.ReadToEndAsync();
        for (var attempt = 0; ; attempt++)
        {
            if (api.HasExited) throw new Exception("API exited: " + await stderr + await stdout);
            try { using var ready = await client.GetAsync("api/notifications"); break; }
            catch (HttpRequestException) when (attempt < 100) { await Task.Delay(100); }
        }
    }
}
finally
{
    await StopApi();
    await db.Database.EnsureDeletedAsync();
    Console.WriteLine("Removed isolated notification test database.");
}

void Check(bool condition, string name)
{
    if (!condition) throw new Exception("Failed: " + name);
    checks++;
    Console.WriteLine("PASS: " + name);
}

async Task Throws<TException>(Func<Task> action, string name) where TException : Exception
{
    try { await action(); }
    catch (TException) { Check(true, name); return; }
    throw new Exception("Expected " + typeof(TException).Name + ": " + name);
}

async Task StopApi()
{
    if (api is null) return;
    if (!api.HasExited) { api.Kill(entireProcessTree: true); await api.WaitForExitAsync(); }
    api.Dispose();
    api = null;
}

static string FindApiRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "TheSecret.API", "TheSecret.API.csproj"))) return Path.Combine(directory.FullName, "TheSecret.API");
        directory = directory.Parent;
    }
    throw new DirectoryNotFoundException("TheSecret.API.csproj was not found.");
}

sealed class TestAuthService(string sessionVersion, params UserResponse[] users) : IAuthService
{
    public string SessionVersion { get; set; } = sessionVersion;
    public UserResponse? GetById(int id) => users.SingleOrDefault(user => user.Id == id);
    public UserResponse? Register(RegisterRequest request) => throw new NotSupportedException();
    public UserResponse? Login(LoginRequest request) => throw new NotSupportedException();
}
