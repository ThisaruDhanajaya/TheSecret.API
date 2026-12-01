using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

public sealed record PublicStore(int Id, string Name, bool IsOwnStore, string? Description, string? LogoUrl,
    string? BannerUrl, string? WebsiteUrl, string? Phone, string? Email, string? Address, string? District,
    DateTime? JoinedAt, int ProductCount, int FollowerCount, double? Rating, int ReviewCount, bool IsFollowing);

[ApiController, Route("api/stores")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StoresController(ApplicationDbContext db, IProductService products) : ControllerBase
{
    private IQueryable<Product> VisibleProducts => db.Products.AsNoTracking().Where(p => p.IsActive && p.Price > 0 && p.StockQuantity > 0
        && (!p.BranchInventoryEnabled || p.BranchProducts.Any(b => b.Branch.IsActive && b.IsAvailable && b.StockQuantity > b.ReservedQuantity
            && (b.Branch.AllowPickup && b.AllowPickup || b.Branch.AllowDelivery && b.AllowHomeDelivery)))
        && (!p.IsPerishable || !p.ExpiresAt.HasValue || p.ExpiresAt > DateTime.UtcNow));

    private async Task<PublicStore?> Summary(int id, CancellationToken ct)
    {
        Vendor? vendor = null;
        StoreSetting? own = null;
        if (id == 0) own = await db.StoreSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == 1, ct);
        else vendor = await db.Vendors.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id && v.IsActive, ct);
        if (id != 0 && vendor is null) return null;
        var productIds = VisibleProducts.Where(p => p.SellerVendorId == (id == 0 ? (int?)null : id)).Select(p => p.Id);
        var reviewProductIds = db.Products.Where(p => p.SellerVendorId == (id == 0 ? (int?)null : id)).Select(p => p.Id);
        var reviews = await db.ProductReviews.AsNoTracking().Where(r => reviewProductIds.Contains(r.ProductId)
            && r.IsApproved && r.IsVerifiedPurchase).Select(r => r.Rating).ToListAsync(ct);
        var userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var user) ? user : 0;
        return new PublicStore(id, vendor?.BusinessName ?? own?.StoreName ?? "The Secret", id == 0,
            vendor?.Description ?? (id == 0 ? own?.Description : null), vendor?.LogoUrl ?? (id == 0 ? own?.LogoUrl : null),
            vendor?.BannerUrl, vendor?.WebsiteUrl ?? (id == 0 ? own?.WebsiteUrl : null),
            vendor?.Phone ?? own?.ContactPhone, vendor?.Email ?? own?.ContactEmail,
            vendor?.Address ?? own?.Address, vendor?.District ?? own?.City, vendor?.CreatedAt,
            await productIds.CountAsync(ct), await db.StoreFollows.CountAsync(f => f.StoreId == id, ct),
            reviews.Count == 0 ? null : Math.Round(reviews.Average(), 1), reviews.Count,
            userId > 0 && await db.StoreFollows.AnyAsync(f => f.StoreId == id && f.UserId == userId, ct));
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? q, CancellationToken ct)
    {
        var query = db.Vendors.AsNoTracking().Where(v => v.IsActive);
        if (!string.IsNullOrWhiteSpace(q)) {
            var term = q.Trim();
            query = query.Where(v => v.BusinessName.Contains(term) || v.District != null && v.District.Contains(term));
        }
        var userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var user) ? user : 0;
        // Correlated aggregates keep directory loading to a fixed number of queries.
        var result = await query.OrderBy(v => v.BusinessName).Select(v => new PublicStore(
            v.Id, v.BusinessName, false, v.Description, v.LogoUrl, v.BannerUrl, v.WebsiteUrl,
            v.Phone, v.Email, v.Address, v.District, v.CreatedAt,
            VisibleProducts.Count(p => p.SellerVendorId == v.Id),
            db.StoreFollows.Count(f => f.StoreId == v.Id),
            db.ProductReviews.Where(r => r.IsApproved && r.IsVerifiedPurchase && db.Products.Any(p => p.Id == r.ProductId && p.SellerVendorId == v.Id)).Select(r => (double?)r.Rating).Average(),
            db.ProductReviews.Count(r => r.IsApproved && r.IsVerifiedPurchase && db.Products.Any(p => p.Id == r.ProductId && p.SellerVendorId == v.Id)),
            userId > 0 && db.StoreFollows.Any(f => f.StoreId == v.Id && f.UserId == userId))).ToListAsync(ct);
        var own = await Summary(0, ct);
        if (own is not null && (string.IsNullOrWhiteSpace(q) || own.Name.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase)
            || own.District?.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) == true)) result.Insert(0, own);
        return Ok(result);
    }

    [HttpGet("{id:int:min(0)}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct) => await Summary(id, ct) is { } store ? Ok(store) : NotFound();

    [HttpGet("{id:int:min(0)}/products")]
    public async Task<IActionResult> Products(int id, CancellationToken ct)
    {
        if (id != 0 && !await db.Vendors.AnyAsync(v => v.Id == id && v.IsActive, ct)) return NotFound();
        return Ok(products.GetAll(availableOnly: true).Where(p => p.SellerVendorId == (id == 0 ? (int?)null : id)));
    }

    [HttpGet("/api/products/{productId:int}/seller")]
    public async Task<IActionResult> Seller(int productId, CancellationToken ct)
    {
        var product = await VisibleProducts.FirstOrDefaultAsync(p => p.Id == productId, ct);
        if (product is null) return NotFound();
        return await Summary(product.SellerVendorId ?? 0, ct) is { } store ? Ok(store) : NotFound();
    }

    [HttpPut("{id:int:min(0)}/follow"), Authorize(Roles = "Customer")]
    public async Task<IActionResult> Follow(int id, CancellationToken ct)
    {
        if (await Summary(id, ct) is null) return NotFound();
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (!await db.StoreFollows.AnyAsync(f => f.StoreId == id && f.UserId == userId, ct)) {
            db.StoreFollows.Add(new StoreFollow { StoreId = id, UserId = userId });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 }) {
                db.ChangeTracker.Clear();
            }
        }
        return Ok(await Summary(id, ct));
    }

    [HttpDelete("{id:int:min(0)}/follow"), Authorize(Roles = "Customer")]
    public async Task<IActionResult> Unfollow(int id, CancellationToken ct)
    {
        if (await Summary(id, ct) is null) return NotFound();
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var link = await db.StoreFollows.SingleOrDefaultAsync(f => f.StoreId == id && f.UserId == userId, ct);
        if (link is not null) { db.StoreFollows.Remove(link); await db.SaveChangesAsync(ct); }
        return Ok(await Summary(id, ct));
    }
}
