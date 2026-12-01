using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

var root = TestPaths.RepositoryRoot;
var database = "TheSecret_Wishlist_" + Guid.NewGuid().ToString("N");
var connection = $@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True";
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
Process? api = null;
var checks = 0;
try
{
    await db.Database.MigrateAsync();
    var product = new Product { Name = "Wishlist gift", SKU = "WISH-TEST", Price = 2800m, StockQuantity = 20 };
    product.Images = [
        new ProductImage { ImageUrl = "/api/media/images/secondary.jpg", SortOrder = 0 },
        new ProductImage { ImageUrl = "/api/media/images/primary.jpg", IsPrimary = true, SortOrder = 5 }
    ];
    db.Products.Add(product);
    await db.SaveChangesAsync();
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = TestPaths.ApiRoot, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    start.ArgumentList.Add(TestPaths.ApiAssembly);
    start.ArgumentList.Add("--urls");
    start.ArgumentList.Add($"http://127.0.0.1:{port}");
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    start.Environment["ConnectionStrings__DefaultConnection"] = connection;
    start.Environment["Jwt__SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    start.Environment["Auth__Admin__Email"] = "";
    start.Environment["Auth__Admin__Password"] = "";
    api = Process.Start(start) ?? throw new Exception("Could not start test API.");
    var stdout = api.StandardOutput.ReadToEndAsync();
    var stderr = api.StandardError.ReadToEndAsync();
    using var customer = Client();
    using var other = Client();
    for (var attempt = 0; ; attempt++)
    {
        if (api.HasExited) throw new Exception("Test API exited: " + await stderr);
        try { using var ready = await customer.GetAsync("openapi/v1.json"); ready.EnsureSuccessStatusCode(); break; }
        catch (HttpRequestException) when (attempt < 100) { await Task.Delay(100); }
    }
    using (var anonymous = await customer.GetAsync("api/wishlist"))
        Check(anonymous.StatusCode == HttpStatusCode.Unauthorized, "anonymous wishlist access requires sign-in");
    await Login(customer, "wishlist@example.test");
    await Login(other, "other-wishlist@example.test");
    var initial = await customer.GetFromJsonAsync<JsonElement>("api/wishlist");
    Check(initial.GetArrayLength() == 0, "wishlist controller resolves its service and lists an empty wishlist");
    using (var added = await customer.PostAsJsonAsync("api/wishlist", new { productId = product.Id }))
    {
        added.EnsureSuccessStatusCode();
        var result = await added.Content.ReadFromJsonAsync<JsonElement>();
        Check(result.GetProperty("productId").GetInt32() == product.Id, "heart-button POST adds the requested product");
        Check(result.GetProperty("imageUrl").GetString() == "/api/media/images/primary.jpg", "add returns the primary product image");
    }
    using (var repeated = await customer.PostAsJsonAsync("api/wishlist", new { productId = product.Id })) {
        repeated.EnsureSuccessStatusCode();
        var result = await repeated.Content.ReadFromJsonAsync<JsonElement>();
        Check(result.GetProperty("imageUrl").GetString() == "/api/media/images/primary.jpg", "repeated add returns the primary product image");
    }
    var saved = await customer.GetFromJsonAsync<JsonElement>("api/wishlist");
    Check(saved.GetArrayLength() == 1, "repeated add keeps a single saved product");
    Check(saved[0].GetProperty("imageUrl").GetString() == "/api/media/images/primary.jpg", "wishlist list returns the primary image instead of null");
    foreach (var image in product.Images) image.IsPrimary = false;
    await db.SaveChangesAsync();
    saved = await customer.GetFromJsonAsync<JsonElement>("api/wishlist");
    Check(saved[0].GetProperty("imageUrl").GetString() == "/api/media/images/secondary.jpg", "wishlist falls back to the first sorted image when no primary is set");
    db.ProductImages.RemoveRange(product.Images);
    await db.SaveChangesAsync();
    saved = await customer.GetFromJsonAsync<JsonElement>("api/wishlist");
    Check(saved[0].GetProperty("imageUrl").ValueKind == JsonValueKind.Null, "products without photos keep the placeholder");
    var state = await customer.GetFromJsonAsync<JsonElement>($"api/wishlist/check/{product.Id}");
    Check(state.GetProperty("isWishlisted").GetBoolean(), "check endpoint returns the selected heart state");
    var otherList = await other.GetFromJsonAsync<JsonElement>("api/wishlist");
    Check(otherList.GetArrayLength() == 0, "another customer cannot see saved wishlist items");
    using (var forbiddenRemove = await other.DeleteAsync($"api/wishlist/{product.Id}"))
        Check(forbiddenRemove.StatusCode == HttpStatusCode.NotFound, "another customer cannot remove this customer's item");
    using (var removed = await customer.DeleteAsync($"api/wishlist/{product.Id}")) removed.EnsureSuccessStatusCode();
    var cleared = await customer.GetFromJsonAsync<JsonElement>("api/wishlist");
    Check(cleared.GetArrayLength() == 0 && !await db.Wishlists.AnyAsync(), "remove clears the persisted wishlist item");
    state = await customer.GetFromJsonAsync<JsonElement>($"api/wishlist/check/{product.Id}");
    Check(!state.GetProperty("isWishlisted").GetBoolean(), "check endpoint clears the heart state after removal");
    Console.WriteLine($"Passed {checks} wishlist HTTP checks against an isolated database.");

    HttpClient Client() => new(new HttpClientHandler { UseCookies = true, UseProxy = false })
        { BaseAddress = new($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(15) };
    async Task Login(HttpClient client, string email)
    {
        var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        using var registered = await client.PostAsJsonAsync("api/auth/register", new { fullName = "Wishlist Tester", email, password });
        registered.EnsureSuccessStatusCode();
        using var loggedIn = await client.PostAsJsonAsync("api/auth/login", new { email, password });
        loggedIn.EnsureSuccessStatusCode();
    }
    void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("FAIL " + message);
        checks++;
        Console.WriteLine("PASS " + message);
    }
}
finally
{
    if (api is { HasExited: false }) { api.Kill(entireProcessTree: true); await api.WaitForExitAsync(); }
    api?.Dispose();
    await db.Database.EnsureDeletedAsync();
}
