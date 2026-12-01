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
using TheSecret.Models.DTOs.Coupons;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

var connection = $@"Server=(localdb)\MSSQLLocalDB;Database=TheSecret_CouponChecks_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
DbContextOptions<ApplicationDbContext> Options() => new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options;
await using var db = new ApplicationDbContext(Options());
var now = DateTimeOffset.UtcNow;
var clock = new TestTimeProvider(now);
var auth = new TestAuthService(Guid.NewGuid().ToString("N"));
var checks = 0;
Process? api = null;
Task<string>? stdout = null;
Task<string>? stderr = null;
try
{
    await db.Database.MigrateAsync();
    var service = new CouponService(db, auth, clock);
    Check((await service.GetAllAsync()).Count == 0, "new database has no coupons");
    Check(await service.GetByIdAsync(999) is null && !await service.SetActiveAsync(999, false)
        && await service.UpdateAsync(999, Request("MISSING")) is null, "missing CRUD targets return null or false");
    var coupon = await service.CreateAsync(Request(" save10 "));
    Check(coupon.Code == "SAVE10" && coupon.IsActive && coupon.UsedCount == 0, "creation normalizes code and initializes state");
    await Throws<InvalidOperationException>(() => service.CreateAsync(Request("Save10")), "duplicate normalized codes are rejected");
    await Throws<ValidationException>(() => service.CreateAsync(Request("BAD", value: 101)), "percentage above 100 is rejected");
    await Throws<ValidationException>(() => service.CreateAsync(Request("BAD", type: "Other")), "unsupported discount types are rejected");
    await Throws<ValidationException>(() => service.CreateAsync(Request("BAD", value: -1)), "negative discounts are rejected");
    await Throws<ValidationException>(() => service.CreateAsync(Request("BAD", value: 1.001m)), "values that cannot be stored exactly are rejected");
    await Throws<ValidationException>(() => service.CreateAsync(Request("BAD", expires: now.AddDays(-2))), "invalid date windows are rejected");
    Check(!(await service.ValidateAsync(1, "save10")).IsValid, "missing carts fail validation");

    var productA = new Product(0, "A", null, 100m, 20);
    var productB = new Product(0, "B", null, 50m, 20);
    db.Products.AddRange(productA, productB);
    await db.SaveChangesAsync();
    var cart = new Cart { UserId = 1, SessionVersion = auth.SessionVersion, Items = [new() { ProductId = productA.Id, Quantity = 2 }, new() { ProductId = productB.Id, Quantity = 1 }] };
    db.Carts.AddRange(cart, new Cart { UserId = 2, SessionVersion = auth.SessionVersion, Items = [new() { ProductId = productA.Id, Quantity = 99 }] });
    await db.SaveChangesAsync();
    var valid = await service.ValidateAsync(1, " save10 ");
    Check(valid.IsValid && valid.Subtotal == 250m && valid.DiscountAmount == 25m && valid.TotalAfterDiscount == 225m, "percentage discount uses the authenticated recipient's cart");
    await db.Products.Where(product => product.Id == productA.Id).ExecuteUpdateAsync(setters => setters.SetProperty(product => product.Price, 200m));
    Check((await service.ValidateAsync(1, "SAVE10")).Subtotal == 450m, "validation reprices products from the database");
    await db.Products.Where(product => product.Id == productA.Id).ExecuteUpdateAsync(setters => setters.SetProperty(product => product.Price, 100m));
    var capped = await service.CreateAsync(Request("CAP", value: 50m, max: 75m));
    Check((await service.ValidateAsync(1, capped.Code)).DiscountAmount == 75m, "maximum-discount cap is enforced");
    var fixedCoupon = await service.CreateAsync(Request("FIXED", type: "Fixed", value: 500m));
    var fixedResult = await service.ValidateAsync(1, fixedCoupon.Code);
    Check(fixedResult.DiscountAmount == 250m && fixedResult.TotalAfterDiscount == 0m, "fixed discounts cannot exceed the subtotal");
    var rounded = await service.CreateAsync(Request("ROUND", value: 33.33m));
    Check((await service.ValidateAsync(1, rounded.Code)).DiscountAmount == 83.32m, "discount rounding uses two-decimal midpoint-to-even behavior");
    var minimum = await service.CreateAsync(Request("MIN", min: 250m));
    Check((await service.ValidateAsync(1, minimum.Code)).IsValid, "minimum spend is inclusive at equality");
    await service.UpdateAsync(minimum.Id, Request("MIN", min: 250.01m));
    Check(!(await service.ValidateAsync(1, "MIN")).IsValid, "subtotal below the minimum is rejected");
    clock.UtcNow = now.AddDays(-1);
    Check((await service.ValidateAsync(1, "SAVE10")).IsValid, "exact start timestamp is valid");
    clock.UtcNow = now.AddDays(-1).AddTicks(-1);
    Check(!(await service.ValidateAsync(1, "SAVE10")).IsValid, "coupon is invalid before its start");
    clock.UtcNow = now.AddDays(1);
    Check(!(await service.ValidateAsync(1, "SAVE10")).IsValid, "exact expiry timestamp is invalid");
    clock.UtcNow = now;
    await service.SetActiveAsync(coupon.Id, false);
    Check(!(await service.ValidateAsync(1, "SAVE10")).IsValid, "inactive coupon is rejected");
    coupon.UsedCount = 2;
    await db.SaveChangesAsync();
    await service.UpdateAsync(coupon.Id, Request("RENAMED"));
    Check(!coupon.IsActive && coupon.UsedCount == 2 && coupon.Code == "RENAMED", "updates preserve usage and activation state");
    await Throws<InvalidOperationException>(() => service.UpdateAsync(coupon.Id, Request("FIXED")), "updates cannot reuse another coupon code");
    var limited = await service.CreateAsync(Request("GLOBAL", usage: 1));
    limited.UsedCount = 1;
    await db.SaveChangesAsync();
    Check(!(await service.ValidateAsync(1, limited.Code)).IsValid, "global usage limit is enforced");

    var sqlUser = new User { FullName = "Fixture", Email = "fixture@example.test", PasswordHash = "fixture" };
    db.Users.Add(sqlUser);
    await db.SaveChangesAsync();
    var address = new Address { UserId = sqlUser.Id, RecipientName = "Fixture", AddressLine1 = "Fixture", City = "Colombo", PhoneNumber = "0112345678" };
    db.Add(address);
    await db.SaveChangesAsync();
    var order = new Order { UserId = sqlUser.Id, AddressId = address.Id, TotalAmount = 250m };
    db.Orders.Add(order);
    await db.SaveChangesAsync();
    var perUser = await service.CreateAsync(Request("PERUSER", perCustomer: 1));
    var redemption = new CouponRedemption { CouponId = perUser.Id, OrderId = order.Id, UserId = 1, SessionVersion = auth.SessionVersion, DiscountAmount = 25m };
    db.CouponRedemptions.Add(redemption);
    await db.SaveChangesAsync();
    Check(!(await service.ValidateAsync(1, perUser.Code)).IsValid && (await service.ValidateAsync(2, perUser.Code)).IsValid, "per-customer limits do not affect another recipient");
    await using (var constraintDb = new ApplicationDbContext(Options()))
    {
        constraintDb.CouponRedemptions.Add(new() { CouponId = fixedCoupon.Id, OrderId = order.Id, UserId = 1, SessionVersion = auth.SessionVersion });
        await Throws<DbUpdateException>(() => constraintDb.SaveChangesAsync(), "database prevents two coupon redemptions on one order");
    }
    var priorSession = auth.SessionVersion;
    auth.SessionVersion = Guid.NewGuid().ToString("N");
    Check((await service.ValidateAsync(1, "FIXED")).Message == "Cart is empty.", "reused user IDs cannot read a previous registry's cart");
    auth.SessionVersion = priorSession;
    var quantity = cart.Items[0].Quantity;
    cart.Items[0].Quantity = 0;
    await db.SaveChangesAsync();
    Check(!(await service.ValidateAsync(1, "FIXED")).IsValid, "invalid cart quantities are rejected");
    cart.Items[0].Quantity = quantity;
    await db.SaveChangesAsync();
    await service.ValidateAsync(1, "FIXED");
    await service.ValidateAsync(1, "FIXED");
    Check(await db.CouponRedemptions.CountAsync() == 1 && (await service.GetByIdAsync(fixedCoupon.Id))!.UsedCount == 0, "preview validation does not redeem or increment usage");
    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();
    await Throws<OperationCanceledException>(() => service.ValidateAsync(1, "FIXED", cancelled.Token), "validation honors cancellation");

    async Task<bool> ConcurrentCreate()
    {
        await using var concurrentDb = new ApplicationDbContext(Options());
        try { await new CouponService(concurrentDb, auth, clock).CreateAsync(Request("RACE")); return true; }
        catch (InvalidOperationException) { return false; }
    }
    var races = await Task.WhenAll(ConcurrentCreate(), ConcurrentCreate());
    Check(races.Count(success => success) == 1 && await db.Coupons.CountAsync(coupon => coupon.Code == "RACE") == 1, "concurrent duplicate creates produce one stored code");

    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    var apiRoot = FindApiRoot();
    var adminPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = TestPaths.ApiRoot, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    start.ArgumentList.Add(TestPaths.ApiAssembly);
    start.ArgumentList.Add("--urls"); start.ArgumentList.Add($"http://127.0.0.1:{port}");
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    start.Environment["ConnectionStrings__DefaultConnection"] = connection;
    start.Environment["Jwt__SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    start.Environment["Auth__Admin__Email"] = "coupon-admin@example.test";
    start.Environment["Auth__Admin__Password"] = adminPassword;
    api = Process.Start(start) ?? throw new Exception("Could not start API.");
    stdout = api.StandardOutput.ReadToEndAsync(); stderr = api.StandardError.ReadToEndAsync();
    using var client = new HttpClient(new HttpClientHandler { UseCookies = false, UseProxy = false }) { BaseAddress = new($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(5) };
    for (var attempt = 0; ; attempt++)
    {
        if (api.HasExited) throw new Exception("API exited: " + await stderr + await stdout);
        try { using var ready = await client.GetAsync("api/admin/coupons"); break; }
        catch (HttpRequestException) when (attempt < 100) { await Task.Delay(100); }
    }
    using (var response = await client.GetAsync("api/admin/coupons")) Check(response.StatusCode == HttpStatusCode.Unauthorized, "anonymous admin requests return 401");
    using (var response = await client.PostAsJsonAsync("api/coupons/validate", new { code = "FIXED" })) Check(response.StatusCode == HttpStatusCode.Unauthorized, "anonymous validation returns 401");
    using (var registered = await client.PostAsJsonAsync("api/auth/register", new { fullName = "Customer", email = "coupon-customer@example.test", password = adminPassword })) registered.EnsureSuccessStatusCode();
    var customer = await Login("coupon-customer@example.test");
    client.DefaultRequestHeaders.Authorization = new("Bearer", customer.AccessToken);
    using (var response = await client.GetAsync("api/admin/coupons")) Check(response.StatusCode == HttpStatusCode.Forbidden, "customer cannot list admin coupons");
    using (var response = await client.PostAsJsonAsync("api/admin/coupons", Request("HIDDEN"))) Check(response.StatusCode == HttpStatusCode.Forbidden, "customer cannot create coupons");
    var tokenSession = new JwtSecurityTokenHandler().ReadJwtToken(customer.AccessToken).Claims.Single(claim => claim.Type == "session_version").Value;
    db.Carts.Add(new() { UserId = customer.User.Id, SessionVersion = tokenSession, Items = [new() { ProductId = productA.Id, Quantity = 2 }, new() { ProductId = productB.Id, Quantity = 1 }] });
    await db.SaveChangesAsync();
    var admin = await Login("coupon-admin@example.test");
    client.DefaultRequestHeaders.Authorization = new("Bearer", admin.AccessToken);
    using var created = await client.PostAsJsonAsync("api/admin/coupons", Request("HTTP"));
    Check(created.StatusCode == HttpStatusCode.Created && created.Headers.Location is not null, "admin creates coupon with a resource location");
    var httpCoupon = (await created.Content.ReadFromJsonAsync<Coupon>())!;
    using (var response = await client.GetAsync(created.Headers.Location)) Check(response.StatusCode == HttpStatusCode.OK, "created coupon can be fetched");
    using (var response = await client.PostAsJsonAsync("api/admin/coupons", Request("http"))) Check(response.StatusCode == HttpStatusCode.Conflict, "duplicate HTTP code returns 409");
    using (var response = await client.PutAsJsonAsync($"api/admin/coupons/{httpCoupon.Id}", Request("HTTP", type: "Fixed", value: 40m))) Check(response.StatusCode == HttpStatusCode.OK, "admin update succeeds");
    using (var response = await client.PostAsJsonAsync("api/admin/coupons", Request("BADHTTP", value: 101))) Check(response.StatusCode == HttpStatusCode.BadRequest, "invalid discount request returns 400");
    using (var response = await client.PatchAsync($"api/admin/coupons/{httpCoupon.Id}/status", JsonContent.Create(new { }))) Check(response.StatusCode == HttpStatusCode.BadRequest, "missing status value cannot silently deactivate a coupon");
    client.DefaultRequestHeaders.Authorization = new("Bearer", customer.AccessToken);
    using (var response = await client.PostAsJsonAsync("api/coupons/validate", new { code = " http ", userId = 1, subtotal = 1m, discountAmount = 9999m }))
    {
        var preview = (await response.Content.ReadFromJsonAsync<CouponValidationResponse>())!;
        Check(response.StatusCode == HttpStatusCode.OK && preview.IsValid && preview.Subtotal == 250m && preview.DiscountAmount == 40m, "customer validation ignores forged recipient IDs and client-supplied totals");
    }
    using (var response = await client.PostAsJsonAsync("api/coupons/validate", new { code = " " })) Check(response.StatusCode == HttpStatusCode.BadRequest, "blank validation code returns 400");
    client.DefaultRequestHeaders.Authorization = new("Bearer", admin.AccessToken);
    using (var response = await client.PatchAsync($"api/admin/coupons/{httpCoupon.Id}/status", JsonContent.Create(new { isActive = false }))) Check(response.StatusCode == HttpStatusCode.NoContent, "admin can deactivate a coupon");
    using (var response = await client.GetAsync("api/admin/coupons/2147483647")) Check(response.StatusCode == HttpStatusCode.NotFound, "missing admin coupon returns 404");
    client.DefaultRequestHeaders.Authorization = new("Bearer", customer.AccessToken);
    using (var response = await client.PostAsJsonAsync("api/coupons/validate", new { code = "HTTP" })) Check(!(await response.Content.ReadFromJsonAsync<CouponValidationResponse>())!.IsValid, "deactivated coupon no longer validates");
    Console.WriteLine($"Passed {checks} coupon checks against an isolated SQL database.");

    async Task<TokenResponse> Login(string email)
    {
        using var response = await client.PostAsJsonAsync("api/auth/token", new { email, password = adminPassword });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }
}
finally
{
    if (api is not null)
    {
        if (!api.HasExited) { api.Kill(entireProcessTree: true); await api.WaitForExitAsync(); }
        api.Dispose();
    }
    await db.Database.EnsureDeletedAsync();
    Console.WriteLine("Removed isolated coupon test database.");
}

CouponRequest Request(string code, string type = "Percentage", decimal value = 10m, decimal min = 0m, decimal? max = null, int? usage = null, int? perCustomer = null, DateTimeOffset? expires = null) => new()
{
    Code = code, DiscountType = type, DiscountValue = value, MinimumOrderAmount = min, MaximumDiscountAmount = max,
    UsageLimit = usage, PerCustomerLimit = perCustomer, StartsAt = now.AddDays(-1), ExpiresAt = expires ?? now.AddDays(1)
};

void Check(bool condition, string name)
{
    if (!condition) throw new Exception("Failed: " + name);
    checks++; Console.WriteLine("PASS: " + name);
}

async Task Throws<TException>(Func<Task> action, string name) where TException : Exception
{
    try { await action(); }
    catch (TException) { Check(true, name); return; }
    throw new Exception("Expected " + typeof(TException).Name + ": " + name);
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

sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => UtcNow;
}

sealed class TestAuthService(string sessionVersion) : IAuthService
{
    public string SessionVersion { get; set; } = sessionVersion;
    public UserResponse? GetById(int id) => id is 1 or 2 ? new(id, "Fixture", $"user{id}@example.test", null, "Customer") : null;
    public UserResponse? Register(RegisterRequest request) => throw new NotSupportedException();
    public UserResponse? Login(LoginRequest request) => throw new NotSupportedException();
}
