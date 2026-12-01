using System.ComponentModel.DataAnnotations;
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
using TheSecret.Models.DTOs.Reviews;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

var connection = $@"Server=(localdb)\MSSQLLocalDB;Database=TheSecret_ReviewChecks_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
DbContextOptions<ApplicationDbContext> Options() => new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options;
await using var db = new ApplicationDbContext(Options());
var clock = new TestTimeProvider();
var session = Guid.NewGuid().ToString("N");
var checks = 0;
Process? api = null;
try
{
    await db.Database.MigrateAsync();
    var alice = new User { FullName = "Alice", Email = "alice@example.test", PasswordHash = "fixture" };
    var bob = new User { FullName = "Bob", Email = "bob@example.test", PasswordHash = "fixture" };
    db.Users.AddRange(alice, bob); await db.SaveChangesAsync();
    var auth = new TestAuthService(session, new(alice.Id, alice.FullName, alice.Email, null, "Customer"), new(bob.Id, bob.FullName, bob.Email, null, "Customer"));
    var service = new ReviewService(db, auth, clock);
    var address = new Address { UserId = alice.Id, RecipientName = "Fixture", PhoneNumber = "0112345678", AddressLine1 = "Fixture", City = "Colombo" };
    var a = new Product(0, "A", null, 100m, 10);
    var b = new Product(0, "B", null, 50m, 10);
    var unrelated = new Product(0, "Unrelated", null, 25m, 10);
    db.AddRange(address, a, b, unrelated); await db.SaveChangesAsync();
    var own = MakeOrder(alice.Id, session, "Delivered", a, b);
    var other = MakeOrder(bob.Id, session, "Delivered", a);
    var pending = MakeOrder(alice.Id, session, "Pending", a);
    var historical = MakeOrder(alice.Id, Guid.NewGuid().ToString("N"), "Delivered", a);
    var anotherPurchase = MakeOrder(alice.Id, session, "Delivered", a);
    db.Orders.AddRange(own, other, pending, historical, anotherPurchase); await db.SaveChangesAsync();
    Check((await service.GetProductReviewsAsync(a.Id)).Count == 0 && (await service.GetAllAsync()).Count == 0, "new database has empty review lists");
    await Throws<ValidationException>(() => service.CreateAsync(alice.Id, Request(own.Id, a.Id, 0)), "invalid ratings are rejected");
    await Throws<ValidationException>(() => service.CreateAsync(alice.Id, Request(own.Id, a.Id, comment: " ")), "blank review comments are rejected");
    await Throws<InvalidOperationException>(() => service.CreateAsync(alice.Id, Request(other.Id, a.Id)), "another user's order cannot be reviewed");
    await Throws<InvalidOperationException>(() => service.CreateAsync(alice.Id, Request(pending.Id, a.Id)), "undelivered orders cannot be reviewed");
    await Throws<InvalidOperationException>(() => service.CreateAsync(alice.Id, Request(historical.Id, a.Id)), "orders from a previous auth registry cannot be claimed by a reused ID");
    await Throws<InvalidOperationException>(() => service.CreateAsync(alice.Id, Request(own.Id, unrelated.Id)), "products outside the purchased order are rejected");
    var first = await service.CreateAsync(alice.Id, Request(own.Id, a.Id, comment: " Great "));
    Check(!first.IsApproved && first.Comment == "Great" && first.ReviewerName == "Alice" && first.CreatedAt.Kind == DateTimeKind.Utc, "creation stores a trimmed, server-attributed, unapproved review");
    Check((await service.GetProductReviewsAsync(a.Id)).Count == 0 && (await service.GetMyReviewsAsync(alice.Id)).Count == 1, "pending reviews are visible only to their author and Admins");
    await Throws<InvalidOperationException>(() => service.CreateAsync(alice.Id, Request(own.Id, a.Id)), "duplicate reviews are rejected by the service");
    await using (var duplicateDb = new ApplicationDbContext(Options()))
    {
        duplicateDb.ProductReviews.Add(new() { UserId = alice.Id, OrderId = own.Id, ProductId = a.Id, SessionVersion = session, ReviewerName = "Alice", Rating = 5, Comment = "Duplicate" });
        await Throws<DbUpdateException>(() => duplicateDb.SaveChangesAsync(), "SQL unique index blocks duplicate user/order/product reviews");
    }
    async Task<bool> ConcurrentCreate()
    {
        await using var concurrentDb = new ApplicationDbContext(Options());
        try { await new ReviewService(concurrentDb, auth, clock).CreateAsync(alice.Id, Request(own.Id, b.Id)); return true; }
        catch (InvalidOperationException) { return false; }
    }
    Check((await Task.WhenAll(ConcurrentCreate(), ConcurrentCreate())).Count(success => success) == 1, "concurrent submissions store one review for a purchased product");
    var secondPurchase = await service.CreateAsync(alice.Id, Request(anotherPurchase.Id, a.Id));
    Check((await service.GetMyReviewsAsync(alice.Id)).Count == 3, "different products and separate orders permit separate reviews");
    Check(await service.UpdateAsync(first.Id, bob.Id, new() { Rating = 1, Comment = "Other" }) is null
        && !await service.DeleteAsync(first.Id, bob.Id), "other users cannot edit or delete a review");
    Check(await service.SetApprovedAsync(first.Id, true) && (await service.GetProductReviewsAsync(a.Id)).Single().Id == first.Id, "approved reviews become public");
    var edited = await service.UpdateAsync(first.Id, alice.Id, new() { Rating = 4, Comment = " Updated " });
    Check(edited is { IsApproved: false, Comment: "Updated" } && (await service.GetProductReviewsAsync(a.Id)).Count == 0, "editing an approved review requires approval again");
    Check((await service.GetAllAsync(false)).Count == 3 && (await service.GetAllAsync(true)).Count == 0, "Admin approval filters are applied");
    await service.SetApprovedAsync(first.Id, true);
    auth.SessionVersion = Guid.NewGuid().ToString("N");
    Check((await service.GetMyReviewsAsync(alice.Id)).Count == 0
        && await service.UpdateAsync(first.Id, alice.Id, new() { Rating = 1, Comment = "Hijack" }) is null
        && !await service.DeleteAsync(first.Id, alice.Id), "reused IDs cannot manage reviews from an older registry");
    Check((await service.GetProductReviewsAsync(a.Id)).Count == 1, "approved public reviews survive registry changes");
    auth.SessionVersion = session;
    Check(await service.DeleteAsync(first.Id, alice.Id) && !await service.DeleteAsync(first.Id, alice.Id), "owner deletion removes the public review and repeats return false");
    await using (var invalidDb = new ApplicationDbContext(Options()))
    {
        invalidDb.ProductReviews.Add(new() { UserId = alice.Id, OrderId = own.Id, ProductId = a.Id, SessionVersion = session, ReviewerName = "Alice", Rating = 6, Comment = "Invalid" });
        await Throws<DbUpdateException>(() => invalidDb.SaveChangesAsync(), "SQL check constraint rejects ratings outside 1 to 5");
    }
    using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
    await Throws<OperationCanceledException>(() => service.CreateAsync(alice.Id, Request(own.Id, a.Id), cancellation.Token), "creation honors cancellation");
    await Throws<OperationCanceledException>(() => service.GetProductReviewsAsync(a.Id, cancellationToken: cancellation.Token), "public listing honors cancellation");
    await Throws<ArgumentOutOfRangeException>(() => service.GetMyReviewsAsync(alice.Id, take: 101), "unbounded review pages are rejected");

    var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
    var apiRoot = FindApiRoot();
    var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = TestPaths.ApiRoot, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    start.ArgumentList.Add(TestPaths.ApiAssembly);
    start.ArgumentList.Add("--urls"); start.ArgumentList.Add($"http://127.0.0.1:{port}");
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    start.Environment["ConnectionStrings__DefaultConnection"] = connection;
    start.Environment["Jwt__SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    start.Environment["Auth__Admin__Email"] = "reviews-admin@example.test";
    start.Environment["Auth__Admin__Password"] = password;
    api = Process.Start(start) ?? throw new Exception("Could not start API.");
    var stdout = api.StandardOutput.ReadToEndAsync(); var stderr = api.StandardError.ReadToEndAsync();
    using var client = new HttpClient(new HttpClientHandler { UseCookies = false, UseProxy = false }) { BaseAddress = new($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(5) };
    for (var attempt = 0; ; attempt++)
    {
        if (api.HasExited) throw new Exception("API exited: " + await stderr + await stdout);
        try { using var ready = await client.GetAsync($"api/products/{a.Id}/reviews"); break; }
        catch (HttpRequestException) when (attempt < 100) { await Task.Delay(100); }
    }
    using (var response = await client.GetAsync($"api/products/{a.Id}/reviews")) Check(response.StatusCode == HttpStatusCode.OK, "approved-product listing is public");
    using (var response = await client.GetAsync("api/reviews/mine")) Check(response.StatusCode == HttpStatusCode.Unauthorized, "anonymous personal listing returns 401");
    using (var response = await client.PostAsJsonAsync("api/reviews", Request(own.Id, a.Id))) Check(response.StatusCode == HttpStatusCode.Unauthorized, "anonymous creation returns 401");
    using (var response = await client.GetAsync("api/admin/reviews")) Check(response.StatusCode == HttpStatusCode.Unauthorized, "anonymous moderation returns 401");
    var httpAlice = await RegisterAndLogin("http-alice@example.test");
    var httpBob = await RegisterAndLogin("http-bob@example.test");
    if (!await db.Users.AnyAsync(user => user.Id == httpBob.User.Id))
    {
        var sqlBob = new User { FullName = "HTTP Bob", Email = "sql-http-bob@example.test", PasswordHash = "fixture" };
        db.Users.Add(sqlBob); await db.SaveChangesAsync();
        if (sqlBob.Id != httpBob.User.Id) throw new Exception("Unexpected SQL/auth fixture ID.");
    }
    var httpSession = new JwtSecurityTokenHandler().ReadJwtToken(httpAlice.AccessToken).Claims.Single(claim => claim.Type == "session_version").Value;
    var httpOrder = MakeOrder(httpAlice.User.Id, httpSession, "Delivered", a);
    db.Orders.Add(httpOrder); await db.SaveChangesAsync();
    client.DefaultRequestHeaders.Authorization = new("Bearer", httpAlice.AccessToken);
    using (var response = await client.GetAsync("api/admin/reviews")) Check(response.StatusCode == HttpStatusCode.Forbidden, "Customer cannot access moderation");
    using (var response = await client.PostAsJsonAsync("api/reviews", new { orderId = httpOrder.Id, productId = a.Id, rating = 6, comment = "Invalid" })) Check(response.StatusCode == HttpStatusCode.BadRequest, "invalid HTTP rating returns 400");
    using var created = await client.PostAsJsonAsync("api/reviews", new { orderId = httpOrder.Id, productId = a.Id, rating = 5, comment = "HTTP review", userId = httpBob.User.Id, reviewerName = "Spoofed", isApproved = true });
    var httpReview = (await created.Content.ReadFromJsonAsync<ReviewResponse>())!;
    Check(created.StatusCode == HttpStatusCode.Created && httpReview.UserId == httpAlice.User.Id
        && !httpReview.IsApproved && httpReview.ReviewerName == "HTTP Fixture", "HTTP creation ignores forged author and approval fields");
    using (var response = await client.PostAsJsonAsync("api/reviews", Request(httpOrder.Id, a.Id))) Check(response.StatusCode == HttpStatusCode.Conflict, "duplicate HTTP review returns 409");
    using (var response = await client.PatchAsync($"api/admin/reviews/{httpReview.Id}/status", JsonContent.Create(new { isApproved = true }))) Check(response.StatusCode == HttpStatusCode.Forbidden, "Customer cannot approve a review");
    client.DefaultRequestHeaders.Authorization = new("Bearer", httpBob.AccessToken);
    using (var response = await client.PostAsJsonAsync("api/reviews", Request(httpOrder.Id, a.Id))) Check(response.StatusCode == HttpStatusCode.Conflict, "another customer cannot review the same purchased order");
    using (var response = await client.PutAsJsonAsync($"api/reviews/{httpReview.Id}", new { rating = 1, comment = "Foreign" })) Check(response.StatusCode == HttpStatusCode.NotFound, "cross-user update returns 404");
    using (var response = await client.DeleteAsync($"api/reviews/{httpReview.Id}")) Check(response.StatusCode == HttpStatusCode.NotFound, "cross-user deletion returns 404");
    var admin = await Login("reviews-admin@example.test");
    client.DefaultRequestHeaders.Authorization = new("Bearer", admin.AccessToken);
    using (var response = await client.GetAsync("api/admin/reviews?isApproved=false")) Check(response.StatusCode == HttpStatusCode.OK, "Admin can list pending reviews");
    using (var response = await client.PatchAsync($"api/admin/reviews/{httpReview.Id}/status", JsonContent.Create(new { }))) Check(response.StatusCode == HttpStatusCode.BadRequest, "missing approval status returns 400");
    using (var response = await client.PatchAsync($"api/admin/reviews/{httpReview.Id}/status", JsonContent.Create(new { isApproved = true }))) Check(response.StatusCode == HttpStatusCode.NoContent, "Admin approval returns 204");
    client.DefaultRequestHeaders.Authorization = null;
    using (var response = await client.GetAsync($"api/products/{a.Id}/reviews"))
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var review = json.RootElement.EnumerateArray().Single();
        Check(review.GetProperty("id").GetInt32() == httpReview.Id
            && !review.TryGetProperty("userId", out _) && !review.TryGetProperty("orderId", out _)
            && !review.TryGetProperty("sessionVersion", out _), "public review responses omit private user/order/session IDs");
    }
    using (var response = await client.GetAsync($"api/products/{a.Id}/reviews?take=101")) Check(response.StatusCode == HttpStatusCode.BadRequest, "public page bounds return 400");
    client.DefaultRequestHeaders.Authorization = new("Bearer", httpAlice.AccessToken);
    var mine = await client.GetFromJsonAsync<ReviewResponse[]>("api/reviews/mine");
    Check(mine is { Length: 1 } && mine[0].Id == httpReview.Id, "personal API listing excludes other users and old registries");
    using (var response = await client.PutAsJsonAsync($"api/reviews/{httpReview.Id}", new { rating = 4, comment = "Edited", isApproved = true }))
        Check(response.StatusCode == HttpStatusCode.OK && !(await response.Content.ReadFromJsonAsync<ReviewResponse>())!.IsApproved, "HTTP edit clears approval even if the caller requests approval");
    Check((await client.GetFromJsonAsync<PublicReviewResponse[]>($"api/products/{a.Id}/reviews")) is { Length: 0 }, "edited content is hidden until approved again");
    using (var response = await client.DeleteAsync($"api/reviews/{httpReview.Id}")) Check(response.StatusCode == HttpStatusCode.NoContent, "owner HTTP deletion returns 204");
    Console.WriteLine($"Passed {checks} review checks against an isolated SQL database.");

    async Task<TokenResponse> RegisterAndLogin(string email)
    {
        using var registered = await client.PostAsJsonAsync("api/auth/register", new { fullName = "HTTP Fixture", email, password }); registered.EnsureSuccessStatusCode();
        return await Login(email);
    }
    async Task<TokenResponse> Login(string email)
    {
        using var response = await client.PostAsJsonAsync("api/auth/token", new { email, password }); response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }
    Order MakeOrder(int userId, string orderSession, string status, params Product[] products) => new()
    {
        UserId = userId, AddressId = address.Id, SessionVersion = orderSession, Status = status,
        TotalAmount = products.Sum(product => product.Price),
        Items = products.Select(product => new OrderItem { ProductId = product.Id, ProductName = product.Name, Quantity = 1, UnitPrice = product.Price, LineTotal = product.Price }).ToList()
    };
}
finally
{
    if (api is not null) { if (!api.HasExited) { api.Kill(entireProcessTree: true); await api.WaitForExitAsync(); } api.Dispose(); }
    await db.Database.EnsureDeletedAsync(); Console.WriteLine("Removed isolated review test database.");
}

static CreateReviewRequest Request(int orderId, int productId, int rating = 5, string comment = "Good") => new() { OrderId = orderId, ProductId = productId, Rating = rating, Comment = comment };
void Check(bool condition, string name)
{
    if (!condition) throw new Exception("Failed: " + name);
    checks++; Console.WriteLine("PASS: " + name);
}
async Task Throws<TException>(Func<Task> action, string name) where TException : Exception
{
    try { await action(); } catch (TException) { Check(true, name); return; }
    throw new Exception("Expected " + typeof(TException).Name + ": " + name);
}
static string FindApiRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null) { if (File.Exists(Path.Combine(directory.FullName, "TheSecret.API", "TheSecret.API.csproj"))) return Path.Combine(directory.FullName, "TheSecret.API"); directory = directory.Parent; }
    throw new DirectoryNotFoundException("TheSecret.API.csproj was not found.");
}
sealed class TestTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _now = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => _now;
}
sealed class TestAuthService(string sessionVersion, params UserResponse[] users) : IAuthService
{
    public string SessionVersion { get; set; } = sessionVersion;
    public UserResponse? GetById(int id) => users.SingleOrDefault(user => user.Id == id);
    public UserResponse? Register(RegisterRequest request) => throw new NotSupportedException();
    public UserResponse? Login(LoginRequest request) => throw new NotSupportedException();
}
