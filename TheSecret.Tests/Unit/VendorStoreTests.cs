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
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using TheSecret.Services.Interfaces;
using Xunit;

namespace TheSecret.Tests.Unit;

public sealed class VendorStoreTests
{
    [Fact]
    public async Task StorefrontSearchOwnershipProfilesFollowsAndSalesUseRealScopedData()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using (var db = new ApplicationDbContext(options)) {
            db.Users.Add(new User { Id = 1, FullName = "Vendor One", Email = "owner@example.test", Role = "Vendor", PasswordHash = "test" });
            db.Users.Add(new User { Id = 2, FullName = "Customer", Email = "buyer@example.test", Role = "Customer", PasswordHash = "test" });
            db.StoreSettings.Add(new StoreSetting { Id = 1, StoreName = "Our Own Store", ContactPhone = "0771234567" });
            db.Vendors.AddRange(new Vendor { Id = 10, BusinessName = "Flower House", Phone = "0771234567", Email = "shop@example.test", ContactPerson = "Private Owner", District = "Kandy" },
                new Vendor { Id = 20, BusinessName = "Other Store", Phone = "0771234567", Email = "other@example.test" },
                new Vendor { Id = 30, BusinessName = "Closed Store", Phone = "0771234567", Email = "closed@example.test", IsActive = false });
            db.VendorUserAccesses.Add(new VendorUserAccess { VendorId = 10, UserId = 1 });
            db.Products.AddRange(new Product { Id = 1, Name = "Roses", Price = 1000, StockQuantity = 10, IsActive = true, SellerVendorId = 10 },
                new Product { Id = 2, Name = "Own Cake", Price = 1500, StockQuantity = 2, IsActive = true },
                new Product { Id = 3, Name = "Unavailable seller", Price = 700, StockQuantity = 3, IsActive = true, SellerVendorId = 30 });
            db.ProductReviews.AddRange(new ProductReview { ProductId = 1, Rating = 4, IsApproved = true, IsVerifiedPurchase = true, Comment = "Great", ReviewerName = "Buyer", SessionVersion = "test" },
                new ProductReview { ProductId = 1, Rating = 1, IsApproved = false, IsVerifiedPurchase = true, Comment = "Pending", ReviewerName = "Buyer", SessionVersion = "test" });
            db.Orders.Add(new Order { Id = 1, UserId = 2, PaymentStatus = "Paid", Status = "Delivered", Items = [new OrderItem { ProductId = 1, SellerVendorId = 10, ProductName = "Roses", Quantity = 2, LineTotal = 2000, UnitPrice = 1000 }] });
            await db.SaveChangesAsync();
        }
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddScoped(_ => new ApplicationDbContext(options));
        builder.Services.AddSingleton(TimeProvider.System); builder.Services.AddScoped<IProductService, ProductService>();
        builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        builder.Services.AddAuthentication("VendorTest").AddScheme<AuthenticationSchemeOptions, VendorTestAuth>("VendorTest", _ => {});
        builder.Services.AddAuthorization(); builder.Services.AddControllers().AddApplicationPart(typeof(StoresController).Assembly);
        await using var app = builder.Build(); app.UseAuthentication(); app.UseAuthorization(); app.MapControllers(); await app.StartAsync();
        try {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            async Task<HttpResponseMessage> Send(HttpMethod method, string url, object? body = null, string? role = null) {
                using var request = new HttpRequestMessage(method, url); if (role is not null) request.Headers.Add("Test-Role", role);
                if (body is not null) request.Content = JsonContent.Create(body); return await http.SendAsync(request);
            }
            var stores = (await http.GetFromJsonAsync<List<PublicStore>>("/api/stores"))!;
            Assert.Contains(stores, s => s.Id == 0 && s.Name == "Our Own Store"); Assert.DoesNotContain(stores, s => s.Id == 30);
            var results = (await http.GetFromJsonAsync<List<PublicStore>>("/api/stores?q=Kandy"))!;
            Assert.Equal(10, Assert.Single(results).Id);
            var seller = (await http.GetFromJsonAsync<PublicStore>("/api/products/1/seller"))!;
            Assert.Equal(10, seller.Id); Assert.Equal(4, seller.Rating); Assert.Equal(1, seller.ReviewCount);
            Assert.Equal(0, (await http.GetFromJsonAsync<PublicStore>("/api/products/2/seller"))!.Id);
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/api/stores/30")).StatusCode);
            Assert.DoesNotContain("Private Owner", await (await http.GetAsync("/api/stores/10")).Content.ReadAsStringAsync());
            var publicProducts = await (await http.GetAsync("/api/stores/10/products")).Content.ReadAsStringAsync();
            Assert.Contains("Roses", publicProducts); Assert.DoesNotContain("Own Cake", publicProducts); Assert.DoesNotContain("purchasePrice", publicProducts);

            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/vendor/stores")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/api/vendor/stores", role: "Customer")).StatusCode);
            var mine = await (await Send(HttpMethod.Get, "/api/vendor/stores", role: "Vendor")).Content.ReadAsStringAsync();
            Assert.Contains("Flower House", mine); Assert.DoesNotContain("Other Store", mine);
            var profile = new { businessName = "Edited Flowers", phone = "0779999999", description = "A public profile", logoUrl = "/api/media/images/logo.png", isActive = false };
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, "/api/vendor/stores/20/profile", profile, "Vendor")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, "/api/vendor/stores/20/products", role: "Vendor")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, "/api/vendor/stores/20/sales", role: "Vendor")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Put, "/api/vendor/stores/10/profile", profile, "Vendor")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, "/api/vendor/stores/10/profile", new { businessName = "Bad", phone = "0771234567", logoUrl = "javascript:alert(1)" }, "Vendor")).StatusCode);
            await using (var verify = new ApplicationDbContext(options)) Assert.True((await verify.Vendors.FindAsync(10))!.IsActive);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, "/api/admin/vendors/20/seller-products/1", role: "Vendor")).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, "/api/admin/vendors/20/seller-products/1", role: "Admin")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, "/api/admin/vendors/10/seller-products/1", role: "Admin")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Put, "/api/admin/vendors/20/seller-products/1", role: "Admin")).StatusCode);
            var sales = await (await Send(HttpMethod.Get, "/api/vendor/stores/10/sales", role: "Vendor")).Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            Assert.Equal(2000, sales.GetProperty("itemSubtotal").GetDecimal());
            Assert.Equal(2, sales.GetProperty("units").GetInt32());
            foreach (var _ in Enumerable.Range(0, 2)) Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, "/api/stores/10/follow", role: "Customer")).StatusCode);
            Assert.Equal(1, (await http.GetFromJsonAsync<PublicStore>("/api/stores/10"))!.FollowerCount);
            Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Delete, "/api/stores/10/follow", role: "Customer")).StatusCode);
            Assert.Equal(0, (await http.GetFromJsonAsync<PublicStore>("/api/stores/10"))!.FollowerCount);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/api/admin/vendors/10/accounts", new { fullName = "New Owner", email = "newowner@example.test" }, "Admin")).StatusCode);
            var account = await Send(HttpMethod.Post, "/api/admin/vendors/10/accounts", new { fullName = "New Owner", email = "newowner@example.test", password = "new secure password", role = "Admin" }, "Admin");
            Assert.Equal(HttpStatusCode.OK, account.StatusCode);
            Assert.DoesNotContain("password", await account.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
            await using (var verifyAccount = new ApplicationDbContext(options)) {
                var created = await verifyAccount.Users.SingleAsync(u => u.Email == "newowner@example.test");
                Assert.Equal("Vendor", created.Role);
                Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<User>().VerifyHashedPassword(created, created.PasswordHash, "new secure password"));
                Assert.True(await verifyAccount.VendorUserAccesses.AnyAsync(a => a.UserId == created.Id && a.VendorId == 10 && a.IsActive));
            }
            await using (var revoke = new ApplicationDbContext(options)) { (await revoke.VendorUserAccesses.SingleAsync(a => a.UserId == 1)).IsActive = false; await revoke.SaveChangesAsync(); }
            Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, "/api/vendor/stores/10/profile", profile, "Vendor")).StatusCode);
        } finally { await app.StopAsync(); }
    }
}

public sealed class VendorTestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() {
        var role = Request.Headers["Test-Role"].ToString(); if (string.IsNullOrEmpty(role)) return Task.FromResult(AuthenticateResult.NoResult());
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, role == "Customer" ? "2" : "1"), new Claim(ClaimTypes.Role, role)], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}
