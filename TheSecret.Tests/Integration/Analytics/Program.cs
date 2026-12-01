using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Analytics;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

var database = "TheSecret_AnalyticsChecks_" + Guid.NewGuid().ToString("N");
var connection = $@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True";
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
Process? api = null;
Task<string>? stdout = null;
Task<string>? stderr = null;
var checks = 0;
try
{
    await db.Database.MigrateAsync();
    var service = new AnalyticsService(db);
    var query = new AnalyticsQuery { From = new(2026, 1, 10), To = new(2026, 1, 13) };
    var empty = await service.GetRevenueAsync(query);
    Check(empty.Count == 4 && empty.All(point => point.Revenue == 0m && point.PaymentCount == 0), "empty revenue fills every date with zero");
    Check((await service.GetOrderStatisticsAsync(query)).TotalOrders == 0, "empty statistics return zero");
    Check((await service.GetTopProductsAsync(query)).Count == 0 && (await service.GetCategorySalesAsync(query)).Count == 0, "empty sales return empty lists");

    var customer = new User { FullName = "Analytics fixture", Email = "fixture@example.test", PasswordHash = "fixture-only", Role = "Customer" };
    db.Users.Add(customer);
    await db.SaveChangesAsync();
    var address = new Address { UserId = customer.Id, RecipientName = "Fixture", PhoneNumber = "0112345678", AddressLine1 = "Fixture", City = "Colombo" };
    var cakes = new Category { Name = "Same category name", Slug = "cakes" };
    var gifts = new Category { Name = "Same category name", Slug = "gifts" };
    db.AddRange(address, cakes, gifts);
    await db.SaveChangesAsync();
    var productA = new Product(0, "Same product name", null, 100m, 100) { CategoryId = cakes.Id };
    var productB = new Product(0, "Same product name", null, 50m, 100) { CategoryId = gifts.Id };
    var productC = new Product(0, "Uncategorized product", null, 25m, 100);
    db.Products.AddRange(productA, productB, productC);
    await db.SaveChangesAsync();

    var first = MakeOrder(Utc(10), "Delivered", (productA, 2, 100m), (productB, 1, 50m), (productC, 1, 25m));
    var second = MakeOrder(Utc(11), "Processing", (productA, 1, 60m));
    var pending = MakeOrder(Utc(12), "Pending", (productB, 10, 50m));
    var refunded = MakeOrder(Utc(12), "Cancelled", (productB, 20, 50m));
    var before = MakeOrder(Utc(9), "Delivered", (productA, 1, 20m));
    var after = MakeOrder(Utc(14), "Delivered", (productA, 1, 30m));
    var foreign = MakeOrder(Utc(12), "Delivered", (productB, 50, 50m));
    var unknown = MakeOrder(Utc(12), "AwaitingStock");
    db.Orders.AddRange(first, second, pending, refunded, before, after, foreign, unknown);
    await db.SaveChangesAsync();
    db.Payments.AddRange(
        MakePayment(first, 100m, "Paid", Utc(11)), MakePayment(first, 175m, "Paid", Utc(11)),
        MakePayment(first, 999m, "Paid", Utc(11), "USD"), MakePayment(first, 999m, "Failed", Utc(11)),
        MakePayment(second, 60m, "Paid", null, createdAt: Utc(12)),
        MakePayment(pending, 500m, "Pending", Utc(12)), MakePayment(refunded, 1000m, "Refunded", Utc(12)),
        MakePayment(before, 20m, "Paid", Utc(10)), MakePayment(after, 30m, "Paid", Utc(14)),
        MakePayment(foreign, 2500m, "Paid", Utc(12), "USD"));
    await db.SaveChangesAsync();

    var revenue = await service.GetRevenueAsync(query);
    Check(revenue.Select(point => point.Revenue).SequenceEqual(new[] { 20m, 275m, 60m, 0m }), "revenue uses payment dates, fallback creation dates, and exclusive upper boundary");
    Check(revenue.Select(point => point.PaymentCount).SequenceEqual(new[] { 1, 2, 1, 0 }) && revenue.All(point => point.Currency == "LKR"), "revenue excludes failed, pending, refunded, and foreign-currency payments");
    var statistics = await service.GetOrderStatisticsAsync(query);
    Check(statistics.TotalOrders == 6 && statistics.PaidOrders == 2, "order counts use order dates and count each paid order once");
    Check(statistics.StatusCounts.Single(status => status.Status == "Delivered").OrderCount == 2
        && statistics.StatusCounts.Any(status => status.Status == "AwaitingStock"), "statistics retain custom order statuses");
    var products = await service.GetTopProductsAsync(query, 2);
    Check(products.Count == 2 && products[0].ProductId == productA.Id && products[0].UnitsSold == 3 && products[0].SalesAmount == 260m, "top products do not multiply items for multiple successful payments");
    Check(products[1].ProductId == productB.Id && products[1].SalesAmount == 50m, "same product names stay separate and sales use captured line totals");
    var categories = await service.GetCategorySalesAsync(query);
    Check(categories.Count == 3 && categories.Single(category => category.CategoryId == cakes.Id).SalesAmount == 260m
        && categories.Single(category => category.CategoryId == gifts.Id).SalesAmount == 50m, "same category names stay separate");
    Check(categories.Single(category => category.CategoryId is null) is { CategoryName: "Uncategorized", SalesAmount: 25m }, "uncategorized sales remain visible");
    var noSales = new AnalyticsQuery { From = new(2026, 1, 13), To = new(2026, 1, 13) };
    Check((await service.GetTopProductsAsync(noSales)).Count == 0, "single-day filter excludes other order dates");
    await Throws<ArgumentException>(() => service.GetRevenueAsync(new() { From = new(2026, 2, 1), To = new(2026, 1, 1) }), "reversed dates are rejected");
    await Throws<ArgumentException>(() => service.GetRevenueAsync(new() { From = new(2025, 1, 1), To = new(2026, 1, 2) }), "oversized ranges are rejected");
    await Throws<ArgumentException>(() => service.GetRevenueAsync(new() { To = DateOnly.MaxValue }), "maximum date cannot overflow exclusive boundary");
    await Throws<ArgumentOutOfRangeException>(() => service.GetTopProductsAsync(query, 0), "invalid top-product limit is rejected");
    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();
    await Throws<OperationCanceledException>(() => service.GetRevenueAsync(query, cancelled.Token), "revenue honors cancellation");
    await Throws<OperationCanceledException>(() => service.GetOrderStatisticsAsync(query, cancelled.Token), "order statistics honor cancellation");
    await Throws<OperationCanceledException>(() => service.GetTopProductsAsync(query, cancellationToken: cancelled.Token), "top products honor cancellation");
    await Throws<OperationCanceledException>(() => service.GetCategorySalesAsync(query, cancelled.Token), "category sales honor cancellation");

    var apiRoot = FindApiRoot();
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = TestPaths.ApiRoot, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    start.ArgumentList.Add(TestPaths.ApiAssembly);
    start.ArgumentList.Add("--urls");
    start.ArgumentList.Add($"http://127.0.0.1:{port}");
    var adminPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    start.Environment["ConnectionStrings__DefaultConnection"] = connection;
    start.Environment["Jwt__SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    start.Environment["Auth__Admin__Email"] = "analytics-admin@example.test";
    start.Environment["Auth__Admin__Password"] = adminPassword;
    api = Process.Start(start) ?? throw new Exception("Could not start test API.");
    stdout = api.StandardOutput.ReadToEndAsync();
    stderr = api.StandardError.ReadToEndAsync();
    using var client = new HttpClient(new HttpClientHandler { UseCookies = false, UseProxy = false }) { BaseAddress = new($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(5) };
    for (var attempt = 0; ; attempt++)
    {
        if (api.HasExited) throw new Exception("API exited: " + await stderr + await stdout);
        try { using var ready = await client.GetAsync("api/admin/analytics/revenue"); break; }
        catch (HttpRequestException) when (attempt < 100) { await Task.Delay(100); }
    }
    var routes = new[] { "revenue", "orders", "top-products", "category-sales" };
    foreach (var route in routes)
    {
        using var response = await client.GetAsync("api/admin/analytics/" + route);
        Check(response.StatusCode == HttpStatusCode.Unauthorized, $"anonymous {route} returns 401");
    }
    using var register = await client.PostAsJsonAsync("api/auth/register", new { fullName = "Analytics customer", email = "analytics-customer@example.test", password = adminPassword });
    Check(register.StatusCode == HttpStatusCode.Created, "test customer registers");
    var customerToken = await GetToken("analytics-customer@example.test");
    client.DefaultRequestHeaders.Authorization = new("Bearer", customerToken);
    foreach (var route in routes)
    {
        using var response = await client.GetAsync("api/admin/analytics/" + route);
        Check(response.StatusCode == HttpStatusCode.Forbidden, $"customer {route} returns 403");
    }
    client.DefaultRequestHeaders.Authorization = new("Bearer", await GetToken("analytics-admin@example.test"));
    foreach (var route in routes)
    {
        using var response = await client.GetAsync($"api/admin/analytics/{route}?from=2026-01-10&to=2026-01-13");
        Check(response.StatusCode == HttpStatusCode.OK, $"admin {route} returns 200 with SQL data");
        if (route == "revenue")
        {
            var data = await response.Content.ReadFromJsonAsync<RevenuePointResponse[]>();
            Check(data is { Length: 4 } && data.Sum(point => point.Revenue) == 355m, "HTTP revenue matches seeded fixtures");
        }
    }
    foreach (var invalid in new[] { "revenue?from=2026-02-01&to=2026-01-01", "revenue?from=2025-01-01&to=2026-02-01", "revenue?from=invalid", "top-products?limit=0", "top-products?limit=101" })
    {
        using var response = await client.GetAsync("api/admin/analytics/" + invalid);
        Check(response.StatusCode == HttpStatusCode.BadRequest, $"invalid query {invalid} returns 400");
    }
    using var defaultResponse = await client.GetAsync("api/admin/analytics/revenue");
    var defaultPoints = await defaultResponse.Content.ReadFromJsonAsync<RevenuePointResponse[]>();
    Check(defaultPoints is { Length: 30 } && defaultPoints[^1].Date == DateOnly.FromDateTime(DateTime.UtcNow), "default range covers the last 30 UTC dates");
    Console.WriteLine($"Passed {checks} analytics checks against an isolated SQL database.");

    async Task<string> GetToken(string email)
    {
        using var response = await client.PostAsJsonAsync("api/auth/token", new { email, password = adminPassword });
        response.EnsureSuccessStatusCode();
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("accessToken").GetString()!;
    }

    Order MakeOrder(DateTime date, string status, params (Product Product, int Quantity, decimal UnitPrice)[] items) => new()
    {
        UserId = customer.Id, AddressId = address.Id, CreatedAt = date, Status = status,
        TotalAmount = items.Sum(item => item.Quantity * item.UnitPrice),
        Items = items.Select(item => new OrderItem { ProductId = item.Product.Id, ProductName = item.Product.Name, Quantity = item.Quantity, UnitPrice = item.UnitPrice, LineTotal = item.Quantity * item.UnitPrice }).ToList()
    };
}
finally
{
    if (api is not null)
    {
        if (!api.HasExited) { api.Kill(entireProcessTree: true); await api.WaitForExitAsync(); }
        api.Dispose();
    }
    await db.Database.EnsureDeletedAsync();
    Console.WriteLine("Removed isolated analytics test database.");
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

static DateTime Utc(int day) => new(2026, 1, day, 0, 0, 0, DateTimeKind.Utc);

static Payment MakePayment(Order order, decimal amount, string status, DateTime? paidAt, string currency = "LKR", DateTime? createdAt = null) => new()
{
    OrderId = order.Id, Amount = amount, Status = status, Currency = currency, PaidAt = paidAt,
    CreatedAt = createdAt ?? new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), Method = "Test"
};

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
