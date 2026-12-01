using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.Entities;

var root = TestPaths.RepositoryRoot;
var directory = Path.Combine(TestPaths.IntegrationRoot, "Postman");
var output = Path.Combine(directory, "results");
Directory.CreateDirectory(output);
var database = "TheSecret_Postman_" + Guid.NewGuid().ToString("N");
var connection = $@"Server=localhost\SQLEXPRESS;Database={database};Trusted_Connection=True;TrustServerCertificate=True";
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
Process? api = null;
try
{
    await db.Database.MigrateAsync();
    var listener = new TcpListener(System.Net.IPAddress.Loopback, 0); listener.Start();
    var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
    var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    var adminEmail = "postman-admin@example.test";
    var customerEmail = "postman-customer@example.test";
    var otherEmail = "postman-other@example.test";
    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = TestPaths.ApiRoot, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    start.ArgumentList.Add(TestPaths.ApiAssembly);
    start.ArgumentList.Add("--urls"); start.ArgumentList.Add($"http://127.0.0.1:{port}");
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    start.Environment["ConnectionStrings__DefaultConnection"] = connection;
    start.Environment["Jwt__SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    start.Environment["Auth__Admin__Email"] = adminEmail;
    start.Environment["Auth__Admin__Password"] = password;
    api = Process.Start(start) ?? throw new Exception("Could not start isolated API.");
    var stdout = api.StandardOutput.ReadToEndAsync(); var stderr = api.StandardError.ReadToEndAsync();
    using var client = new HttpClient(new HttpClientHandler { UseCookies = false, UseProxy = false }) { BaseAddress = new($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(15) };
    for (var attempt = 0; ; attempt++)
    {
        if (api.HasExited) throw new Exception("API exited: " + await stderr + await stdout);
        try { using var ready = await client.GetAsync("openapi/v1.json"); ready.EnsureSuccessStatusCode(); break; }
        catch (HttpRequestException) when (attempt < 100) { await Task.Delay(100); }
    }
    foreach (var email in new[] { customerEmail, otherEmail })
    {
        using var registered = await client.PostAsJsonAsync("api/auth/register", new { fullName = email == customerEmail ? "Postman Customer" : "Other Customer", email, password });
        registered.EnsureSuccessStatusCode();
    }
    var admin = await Login(adminEmail);
    var customer = await Login(customerEmail);
    var other = await Login(otherEmail);
    var session = new JwtSecurityTokenHandler().ReadJwtToken(customer.AccessToken).Claims.Single(claim => claim.Type == "session_version").Value;
    foreach (var identity in new[] { admin.User, customer.User, other.User })
    {
        var user = await db.Users.AsNoTracking().SingleAsync(user => user.Id == identity.Id);
        if (user.Email != identity.Email || user.Role != identity.Role)
            throw new Exception("Persisted authentication identity alignment failed.");
    }
    var category = new Category { Name = "Fixture Cakes", Description = "Postman isolated fixture", Slug = "fixture-cakes", IsActive = true };
    var address = new Address { UserId = customer.User.Id, RecipientName = "Fixture", AddressLine1 = "Test address", City = "Kurunegala", PhoneNumber = "0112345678" };
    db.AddRange(category, address); await db.SaveChangesAsync();
    var products = new[]
    {
        new Product(0, "Chocolate Birthday Cake", "Premium Chocolate Cake", 4500m, 10) { CategoryId = category.Id },
        new Product(0, "Red Rose Bouquet", "Beautiful Red Rose Bouquet", 3500m, 15) { CategoryId = category.Id },
        new Product(0, "Surprise Gift Box", "Customized Surprise Gift Box", 5500m, 8) { CategoryId = category.Id }
    };
    db.Products.AddRange(products); await db.SaveChangesAsync();
    var now = DateTime.UtcNow;
    var delivered = Order(customer.User.Id, "Delivered", products[0], 2);
    var pending = Order(customer.User.Id, "Pending", products[1], 1);
    var otherOrder = Order(other.User.Id, "Delivered", products[0], 1);
    db.Orders.AddRange(delivered, pending, otherOrder); await db.SaveChangesAsync();
    db.Payments.AddRange(new Payment { OrderId = delivered.Id, Amount = 9000m, Currency = "LKR", Method = "Card", Status = "Paid", PaidAt = now.AddDays(-1) },
        new Payment { OrderId = otherOrder.Id, Amount = 4500m, Currency = "LKR", Method = "Cash", Status = "Paid", PaidAt = now.AddDays(-1) });
    db.Deliveries.Add(new Delivery { OrderId = delivered.Id, Status = "Delivered", DeliveryMethod = "Own", DeliveryFee = 250m, DeliveredAt = now.AddHours(-12) });
    db.Carts.Add(new Cart { UserId = customer.User.Id, SessionVersion = session, Items = [new() { ProductId = products[0].Id, Quantity = 2 }] });
    var note = new Notification { UserId = customer.User.Id, SessionVersion = session, Title = "Fixture notification", Message = "Read and delete this fixture", Type = "Order", OrderId = delivered.Id };
    db.Notifications.AddRange(note, new Notification { UserId = customer.User.Id, SessionVersion = session, Title = "Second fixture", Message = "Mark-all fixture", Type = "General" });
    db.ProductReviews.Add(new ProductReview { UserId = other.User.Id, SessionVersion = session, ReviewerName = other.User.FullName, OrderId = otherOrder.Id, ProductId = products[0].Id, Rating = 4, Comment = "Approved fixture", Status = "Approved", IsApproved = true, IsVerifiedPurchase = true });
    var image = new ProductImage { ProductId = products[0].Id, ImageUrl = "/test-fixtures/seed.png", IsPrimary = true, SortOrder = 0 };
    db.ProductImages.Add(image); await db.SaveChangesAsync();
    var imagePath = Path.Combine(directory, "pixel.png");
    await File.WriteAllBytesAsync(imagePath, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII="));
    var values = new Dictionary<string, string>
    {
        ["baseUrl"] = $"http://127.0.0.1:{port}", ["adminEmail"] = adminEmail, ["adminPassword"] = password,
        ["customerEmail"] = customerEmail, ["customerPassword"] = password, ["otherEmail"] = otherEmail,
        ["registrationEmail"] = "postman-registration@example.test", ["customerId"] = customer.User.Id.ToString(),
        ["otherUserId"] = other.User.Id.ToString(), ["fixtureProductId"] = products[0].Id.ToString(),
        ["fixtureCategoryId"] = category.Id.ToString(), ["orderId"] = delivered.Id.ToString(),
        ["notificationId"] = note.Id.ToString(), ["imageId"] = image.Id.ToString(), ["imagePath"] = imagePath,
        ["start"] = now.Date.AddDays(-30).ToString("O"), ["end"] = now.Date.AddDays(1).ToString("O"),
        ["bannerStart"] = now.AddDays(-1).ToString("O"), ["bannerEnd"] = now.AddDays(30).ToString("O")
    };
    await File.WriteAllTextAsync(Path.Combine(output, "fixture.json"), JsonSerializer.Serialize(new { values, database }, new JsonSerializerOptions { WriteIndented = true }));
    await File.WriteAllTextAsync(Path.Combine(output, "openapi.json"), await client.GetStringAsync("openapi/v1.json"));
    await Run("node", Path.Combine(directory, "build-collection.cjs"), Path.Combine(output, "fixture.json"), Path.Combine(output, "openapi.json"), directory);
    Console.WriteLine("READY: isolated API " + values["baseUrl"]);
    Console.WriteLine("RUNTIME_COLLECTION: " + Path.Combine(output, "TheSecret.API.runtime.postman_collection.json"));
    Console.WriteLine("Fixture database: " + database);
    var stopFile = Path.Combine(output, database + ".stop");
    await File.WriteAllTextAsync(Path.Combine(output, "ready.json"), JsonSerializer.Serialize(new { baseUrl = values["baseUrl"], database, stopFile }));
    Console.WriteLine("STOP_FILE: " + stopFile);
    if (args.Contains("--run"))
    {
        var newman = Path.Combine(Path.GetTempPath(), "TheSecretNewman-6.2.3", "node_modules", "newman");
        await Run("node", Path.Combine(directory, "run-newman.cjs"), newman, directory);
        await VerifyPersistence();
    }
    else
    {
        var deadline = DateTime.UtcNow.AddMinutes(30);
        while (!File.Exists(stopFile) && DateTime.UtcNow < deadline) await Task.Delay(250);
    }

    async Task VerifyPersistence()
    {
        var checks = 0;
        void Check(bool passed, string label)
        {
            if (!passed) throw new Exception("Persistence check failed: " + label);
            checks++;
            Console.WriteLine("PASS SQL persistence: " + label);
        }
        var placed = await db.Orders.AsNoTracking().Where(order => order.UserId == customer.User.Id && order.Status == "Delivered")
            .OrderByDescending(order => order.Id).FirstAsync();
        var persistentReview = await db.ProductReviews.AsNoTracking().SingleAsync(review => review.Comment == "Persistent SQL workflow review");
        var uploaded = await db.ProductImages.AsNoTracking().SingleAsync(image => image.Data != null);
        var persistedCart = await db.Carts.AsNoTracking().Include(cart => cart.Items).SingleAsync(cart => cart.UserId == customer.User.Id);
        Check(placed.Subtotal == 4500m && placed.TotalAmount == 4250m && placed.DiscountAmount == 500m, "order amounts stored in SQL");
        Check(await db.OrderItems.AnyAsync(item => item.OrderId == placed.Id && item.Quantity == 1 && item.UnitPrice == 4500m), "order lines stored in SQL");
        Check(await db.Payments.CountAsync(payment => payment.OrderId == placed.Id && payment.Status == "Paid") == 1, "one successful COD record");
        Check(await db.CouponRedemptions.AnyAsync(redemption => redemption.OrderId == placed.Id && redemption.DiscountAmount == 500m), "coupon redemption stored in SQL");
        Check(await db.Coupons.AnyAsync(coupon => coupon.Code == "POSTMAN10" && coupon.UsedCount == 1), "coupon usage count committed");
        Check(await db.Deliveries.AnyAsync(delivery => delivery.OrderId == placed.Id && delivery.Status == "Delivered" && delivery.DeliveredAt != null), "delivery completion stored in SQL");
        Check(uploaded.Data!.Length > 0 && uploaded.ContentType == "image/png", "image binary stored in SQL without local upload files");
        Check(persistedCart.Items.Single().Quantity == 2, "remaining cart saved in SQL");
        Check(await db.Addresses.CountAsync(address => address.UserId == customer.User.Id && address.IsDefault) == 1, "one default SQL address");

        api!.Kill(entireProcessTree: true);
        await api.WaitForExitAsync(); await stdout; await stderr; api.Dispose();
        api = Process.Start(start) ?? throw new Exception("Could not restart API.");
        stdout = api.StandardOutput.ReadToEndAsync(); stderr = api.StandardError.ReadToEndAsync();
        for (var attempt = 0; ; attempt++)
        {
            if (api.HasExited) throw new Exception("Restart failed: " + await stderr + await stdout);
            try { using var ready = await client.GetAsync("openapi/v1.json"); ready.EnsureSuccessStatusCode(); break; }
            catch (HttpRequestException) when (attempt < 150) { await Task.Delay(100); }
        }
        customer = await Login(customerEmail); admin = await Login(adminEmail); other = await Login(otherEmail);
        async Task<JsonElement> Get(string path, string token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Authorization = new("Bearer", token);
            using var response = await client.SendAsync(request); response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }
        var cartJson = await Get("api/cart", customer.AccessToken);
        Check(cartJson.GetProperty("items").EnumerateArray().Single().GetProperty("quantity").GetInt32() == 2, "cart visible after restart");
        Check((await Get("api/orders/" + placed.Id, customer.AccessToken)).GetProperty("status").GetString() == "Delivered", "order visible after restart");
        Check((await Get("api/payments/orders/" + placed.Id, customer.AccessToken)).GetProperty("status").GetString() == "Paid", "payment visible after restart");
        Check((await Get("api/deliveries/orders/" + placed.Id, customer.AccessToken)).GetProperty("status").GetString() == "Delivered", "delivery visible after restart");
        Check((await Get("api/addresses", customer.AccessToken)).GetArrayLength() > 0, "addresses visible after restart");
        Check((await Get("api/products/" + products[0].Id, customer.AccessToken)).GetProperty("stockQuantity").GetInt32() == 9, "stock saved after restart");
        Check((await Get("api/notifications", customer.AccessToken)).EnumerateArray().Any(note => note.GetProperty("orderId").ValueKind == JsonValueKind.Number && note.GetProperty("orderId").GetInt32() == placed.Id), "notifications visible after restart");
        Check((await Get("api/users/me", customer.AccessToken)).GetProperty("id").GetInt32() == customer.User.Id, "profile resolves stable SQL user");
        Check((await Get("api/admin/reviews", admin.AccessToken)).EnumerateArray().Any(review => review.GetProperty("id").GetInt32() == persistentReview.Id), "reviews visible after restart");
        Check((await Get("api/admin/coupons", admin.AccessToken)).EnumerateArray().Any(coupon => coupon.GetProperty("code").GetString() == "POSTMAN10"), "coupons visible after restart");
        Check((await Get("api/admin/marketing/banners", admin.AccessToken)).GetArrayLength() > 0, "marketing records survive restart");
        Check((await Get("api/store/settings", customer.AccessToken)).GetProperty("storeName").GetString() == "Postman Test Store", "store settings survive restart");
        using (var image = await client.GetAsync(uploaded.ImageUrl))
            Check(image.IsSuccessStatusCode && (await image.Content.ReadAsByteArrayAsync()).SequenceEqual(uploaded.Data), "image bytes served after restart");
        using (var edit = new HttpRequestMessage(HttpMethod.Put, "api/reviews/" + persistentReview.Id)
        { Content = JsonContent.Create(new { orderId = placed.Id, rating = 4, comment = "Updated after restart" }) })
        {
            edit.Headers.Authorization = new("Bearer", customer.AccessToken);
            using var response = await client.SendAsync(edit);
            Check(response.StatusCode == System.Net.HttpStatusCode.NoContent, "review owner can update after restart");
        }
        // Competing checkouts may not oversell a shared product.
        await db.Products.Where(product => product.Id == products[1].Id).ExecuteUpdateAsync(update => update.SetProperty(product => product.StockQuantity, 1));
        async Task<HttpResponseMessage> Post(string path, object body, string token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
            request.Headers.Authorization = new("Bearer", token);
            return await client.SendAsync(request);
        }
        foreach (var identity in new[] { customer, other })
        {
            using var clear = new HttpRequestMessage(HttpMethod.Delete, "api/cart"); clear.Headers.Authorization = new("Bearer", identity.AccessToken);
            using var cleared = await client.SendAsync(clear); cleared.EnsureSuccessStatusCode();
            using var added = await Post("api/cart/items", new { productId = products[1].Id, quantity = 1 }, identity.AccessToken); added.EnsureSuccessStatusCode();
        }
        using var otherAddressResponse = await Post("api/addresses", new { recipientName = "Other Customer", phoneNumber = "0771234567", addressLine1 = "Other test address", city = "Kurunegala" }, other.AccessToken);
        otherAddressResponse.EnsureSuccessStatusCode();
        var otherAddressId = (await otherAddressResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var customerAddressId = await db.Addresses.Where(address => address.UserId == customer.User.Id && address.IsDefault).Select(address => address.Id).SingleAsync();
        var races = await Task.WhenAll(Post("api/orders", new { addressId = customerAddressId }, customer.AccessToken), Post("api/orders", new { addressId = otherAddressId }, other.AccessToken));
        Check(races.Count(response => response.StatusCode == System.Net.HttpStatusCode.Created) == 1 && races.Count(response => response.StatusCode == System.Net.HttpStatusCode.Conflict) == 1, "competing checkouts cannot oversell");
        foreach (var response in races) response.Dispose();
        Check(await db.Products.Where(product => product.Id == products[1].Id).Select(product => product.StockQuantity).SingleAsync() == 0, "stock never goes negative");
        Check(await db.Carts.Include(cart => cart.Items).CountAsync(cart => (cart.UserId == customer.User.Id || cart.UserId == other.User.Id) && cart.Items.Any()) == 1, "failed checkout preserves the losing cart");
        await File.WriteAllTextAsync(Path.Combine(output, "persistence.json"), JsonSerializer.Serialize(new { checksPassed = checks, restartVerified = true, concurrentCheckoutVerified = true, databaseIsolated = true }));
        Console.WriteLine($"Passed {checks} SQL persistence/restart/concurrency checks.");
    }

    async Task<TokenResponse> Login(string email)
    {
        using var response = await client.PostAsJsonAsync("api/auth/token", new { email, password }); response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }
    Order Order(int userId, string status, Product product, int quantity) => new()
    {
        UserId = userId, AddressId = address.Id, SessionVersion = session, Status = status,
        CreatedAt = now.AddDays(-2), PaymentStatus = status == "Delivered" ? "Paid" : "Pending",
        TotalAmount = product.Price * quantity, Subtotal = product.Price * quantity,
        Items = [new() { ProductId = product.Id, ProductName = product.Name, Quantity = quantity, UnitPrice = product.Price, LineTotal = product.Price * quantity }]
    };
}
finally
{
    if (api is not null) { if (!api.HasExited) { api.Kill(entireProcessTree: true); await api.WaitForExitAsync(); } api.Dispose(); }
    await db.Database.EnsureDeletedAsync();
    var fixture = Path.Combine(output, "fixture.json");
    if (File.Exists(fixture)) await File.WriteAllTextAsync(fixture, JsonSerializer.Serialize(new { database, cleanedUp = true }));
    var runtimeCollection = Path.Combine(output, "TheSecret.API.runtime.postman_collection.json");
    if (File.Exists(runtimeCollection))
    {
        var document = System.Text.Json.Nodes.JsonNode.Parse(await File.ReadAllTextAsync(runtimeCollection))!;
        foreach (var variable in document["variable"]!.AsArray())
        {
            var key = variable!["key"]!.GetValue<string>();
            if (key.Contains("password", StringComparison.OrdinalIgnoreCase) || key.Contains("token", StringComparison.OrdinalIgnoreCase)) variable["value"] = string.Empty;
        }
        await File.WriteAllTextAsync(runtimeCollection, document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
    Console.WriteLine("Cleaned up the isolated Postman API and database; TheSecretDB was not modified.");
}

static async Task Run(string program, params string[] arguments)
{
    var start = new ProcessStartInfo(program)
    {
        UseShellExecute = false, CreateNoWindow = true,
        RedirectStandardOutput = true, RedirectStandardError = true
    };
    foreach (var argument in arguments) start.ArgumentList.Add(argument);
    using var process = Process.Start(start) ?? throw new Exception("Could not start " + program);
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    var output = await stdout; var errors = await stderr;
    if (process.ExitCode != 0) throw new Exception(program + " exited with " + process.ExitCode + "\n" + output + errors);
    Console.Write(output); Console.Error.Write(errors);
}
