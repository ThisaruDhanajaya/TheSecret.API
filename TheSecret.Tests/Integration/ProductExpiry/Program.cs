using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Products;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

var database = "TheSecret_ProductExpiry_" + Guid.NewGuid().ToString("N");
var connection = $@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True";
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
var now = new DateTimeOffset(2026, 11, 12, 12, 0, 0, TimeSpan.Zero);
var clock = new TestTimeProvider(now);
var checks = 0;
var categoryId = 0;
try
{
    // Insert an existing catalog row before applying this feature's migration.
    await db.GetService<IMigrator>().MigrateAsync("20261112105318_AddBannerPlacements");
    await db.Database.ExecuteSqlRawAsync("INSERT INTO [Products] ([Name], [Description], [Price], [StockQuantity], [SKU], [IsCustomizable], [IsActive]) VALUES (N'Legacy product', NULL, 100, 5, N'LEGACY', 0, 1)");
    await db.Database.MigrateAsync();
    var service = new ProductService(db, clock);
    var legacy = service.GetAll().Single();
    Check(!legacy.IsPerishable && !legacy.IsExpired && legacy.ManufacturedAt is null && legacy.ExpiresAt is null && legacy.UpdatedAt is null,
        "migration preserves existing products as untracked with nullable dates");
    Check(legacy.CreatedAt != default && legacy.CreatedAt.Kind == DateTimeKind.Utc, "existing product creation timestamp is backfilled in UTC");
    Check(!legacy.IsFeatured && legacy.FeaturedOrder == 0, "featured migration preserves existing products with non-featured defaults");
    Check(db.Model.FindEntityType(typeof(Product))!.FindProperty("IsExpired") is null, "computed expiry status is not stored in SQL");
    var category = new Category { Name = "Expiry fixtures", Slug = "expiry-fixtures" };
    db.Categories.Add(category); await db.SaveChangesAsync(); categoryId = category.Id;

    var created = service.Create(Request("TRACKED"));
    Check(created.IsPerishable && created.ManufacturedAt == now.AddDays(-1).UtcDateTime && created.ExpiresAt == now.AddDays(8).UtcDateTime,
        "creation persists both product dates");
    Check(created.CreatedAt == now.UtcDateTime && created.UpdatedAt is null && !created.IsExpired, "creation assigns server timestamp and computes fresh status");
    Check(created.ManufacturedAt!.Value.Kind == DateTimeKind.Utc && created.ExpiresAt!.Value.Kind == DateTimeKind.Utc, "date response timestamps have UTC kind");
    Check(created.Images.Single().ImageUrl == "/assets/images/gifts/chocolate-box.png", "existing image metadata survives response mapping");
    var fetched = service.GetById(created.Id)!;
    Check(fetched.ExpiresAt == created.ExpiresAt && service.GetAll().Single(p => p.Id == created.Id).ExpiresAt == created.ExpiresAt,
        "list and detail responses expose persisted dates");

    clock.UtcNow = now.AddHours(1);
    var updated = service.Update(created.Id, Request("TRACKED", expires: now.AddDays(7).UtcDateTime))!;
    Check(updated.CreatedAt == created.CreatedAt && updated.UpdatedAt == clock.UtcNow.UtcDateTime, "editing preserves creation date and stamps update date");
    Check(updated.ExpiresAt == now.AddDays(7).UtcDateTime, "edited expiry is persisted");
    db.ChangeTracker.Clear();
    Check((await db.Products.AsNoTracking().SingleAsync(p => p.Id == created.Id)).UpdatedAt == clock.UtcNow.UtcDateTime,
        "system timestamps are saved in the database");
    clock.UtcNow = now.AddDays(7).AddTicks(-1);
    Check(!service.GetById(created.Id)!.IsExpired, "product is valid immediately before expiry");
    clock.UtcNow = now.AddDays(7);
    Check(service.GetById(created.Id)!.IsExpired && service.GetAll().Single(p => p.Id == created.Id).IsExpired, "expiry timestamp is inclusive in detail and list responses");
    Check(service.GetById(created.Id)!.IsActive, "expiry metadata does not silently change product activation");
    var cleared = service.Update(created.Id, Request("TRACKED", tracked: false))!;
    Check(!cleared.IsPerishable && cleared.ManufacturedAt is null && cleared.ExpiresAt is null && !cleared.IsExpired, "disabling tracking clears both stored dates");
    Check(cleared.CreatedAt == created.CreatedAt, "disabling tracking preserves creation history");

    Invalid(Request("MISSING", missingManufacture: true), "tracked products require a manufacturing date");
    Invalid(Request("MISSING", missingExpiry: true), "tracked products require an expiry date");
    Invalid(Request("EQUAL", expires: now.AddDays(-1).UtcDateTime), "equal manufacturing and expiry dates are rejected");
    Invalid(Request("REVERSED", expires: now.AddDays(-2).UtcDateTime), "expiry before manufacture is rejected");
    Invalid(Request("UNTRACKED", tracked: false, keepDates: true), "untracked products cannot submit date values");
    Invalid(Request("PRICE", price: 0m), "existing product price validation is retained");
    Invalid(Request("STOCK", stock: -1), "existing stock validation is retained");
    Throws(() => service.Create(Request("CATEGORY", category: int.MaxValue)), "existing category validation is retained");
    Invalid(Request(""), "existing SKU validation is retained");
    var before = service.GetById(created.Id)!;
    Throws(() => service.Update(created.Id, Request("TRACKED", missingExpiry: true)), "invalid update is rejected");
    db.ChangeTracker.Clear();
    Check(service.GetById(created.Id)!.UpdatedAt == before.UpdatedAt && !service.GetById(created.Id)!.IsPerishable,
        "rejected updates preserve saved dates and timestamps");
    Check(service.Update(int.MaxValue, Request("MISSING")) is null && service.GetById(int.MaxValue) is null, "missing products keep existing null behavior");
    var unspecified = service.Create(Request("UTC", manufactured: DateTime.SpecifyKind(now.UtcDateTime, DateTimeKind.Unspecified), expires: DateTime.SpecifyKind(now.AddDays(1).UtcDateTime, DateTimeKind.Unspecified)));
    Check(unspecified.ManufacturedAt == now.UtcDateTime && unspecified.ManufacturedAt.Value.Kind == DateTimeKind.Utc, "timestamps without offsets are treated as UTC");
    Check(service.Delete(unspecified.Id) && service.GetById(unspecified.Id) is null, "product deletion still works");
    clock.UtcNow = now;
    var deal = service.Create(Request("DEAL", deal: true, price: 100, dealPrice: 80, dealStart: now.UtcDateTime, dealEnd: now.AddHours(1).UtcDateTime));
    Check(deal.IsCurrentlyDeal && deal.EffectivePrice == 80 && deal.DiscountPercentage == 20, "weekly deal computes effective price and discount");
    Check((await service.GetWeeklyDealsAsync()).Any(p=>p.Id==deal.Id), "weekly deal starts inclusively");
    clock.UtcNow = now.AddTicks(-1);
    Check(!(await service.GetWeeklyDealsAsync()).Any(p=>p.Id==deal.Id), "future weekly deal is hidden");
    clock.UtcNow = now.AddHours(1);
    Check(!(await service.GetWeeklyDealsAsync()).Any(p=>p.Id==deal.Id) && service.GetById(deal.Id)!.EffectivePrice == 100, "deal expiry is exclusive and price returns to regular price");
    clock.UtcNow = now;
    Invalid(Request("BAD-DEAL", deal: true), "weekly deal requires a discounted price");
    Invalid(Request("EQUAL-DEAL", price: 100, deal: true, dealPrice: 100), "weekly deal must be lower than regular price");
    Invalid(Request("NEGATIVE-DEAL", deal: true, dealPrice: -1), "weekly deal price must be positive");
    Invalid(Request("DATES-DEAL", deal: true, dealPrice: 80, dealStart: now.UtcDateTime, dealEnd: now.AddTicks(-1).UtcDateTime), "weekly deal requires a valid schedule");
    Invalid(Request("CENTS-DEAL", deal: true, dealPrice: 80.001m), "weekly deal price keeps monetary precision");
    Console.WriteLine($"Passed {checks} product expiry checks against an isolated SQL database.");
}
finally
{
    if (!database.StartsWith("TheSecret_ProductExpiry_", StringComparison.Ordinal)) throw new Exception("Unexpected cleanup target.");
    await db.Database.EnsureDeletedAsync();
    Console.WriteLine("Removed isolated product expiry database.");
}

ProductRequest Request(string sku, bool tracked = true, DateTime? manufactured = null, DateTime? expires = null,
    bool missingManufacture = false, bool missingExpiry = false, bool keepDates = false, decimal price = 3500m, int stock = 25, int? category = null,
    bool deal = false, decimal? dealPrice = null, DateTime? dealStart = null, DateTime? dealEnd = null) => new()
{
    Name = "Chocolate fixture", SKU = sku, Price = price, StockQuantity = stock, CategoryId = category ?? categoryId,
    ImageUrl = "/assets/images/gifts/chocolate-box.png", IsPerishable = tracked,
    ManufacturedAt = (!tracked && !keepDates) || missingManufacture ? null : manufactured ?? now.AddDays(-1).UtcDateTime,
    ExpiresAt = (!tracked && !keepDates) || missingExpiry ? null : expires ?? now.AddDays(8).UtcDateTime,
    IsDealOfWeek = deal, DealPrice = dealPrice, DealStartDate = dealStart, DealEndDate = dealEnd
};
void Check(bool condition, string label) { if (!condition) throw new Exception("Failed: " + label); checks++; Console.WriteLine("PASS: " + label); }
void Throws(Action action, string label)
{
    try { action(); } catch (ApiException e) when (e.StatusCode == 400) { Check(true, label); return; }
    throw new Exception("Expected HTTP 400 validation error: " + label);
}
void Invalid(ProductRequest request, string label)
{
    Check(!Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), true), label + " (request contract)");
    Throws(() => new ProductService(db, clock).Create(request), label + " (service)");
}
sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => UtcNow;
}
