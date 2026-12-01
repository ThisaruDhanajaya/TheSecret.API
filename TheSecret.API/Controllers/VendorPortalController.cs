using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Vendors;
using TheSecret.Models.Entities;

namespace TheSecret.API.Controllers;

[ApiController, Route("api/vendor/stores"), Authorize(Roles = "Vendor")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VendorPortalController(ApplicationDbContext db) : ControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private IQueryable<Vendor> MyStores => db.Vendors.Where(v => v.IsActive && db.VendorUserAccesses
        .Any(a => a.VendorId == v.Id && a.UserId == UserId && a.IsActive && a.User.IsActive));

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await MyStores.AsNoTracking()
        .Select(v => new { v.Id, v.BusinessName, v.Description, v.Phone, v.Email, v.Address, v.District,
            v.LogoUrl, v.BannerUrl, v.WebsiteUrl, v.CreatedAt,
            ProductCount = db.Products.Count(p => p.SellerVendorId == v.Id),
            LiveProducts = db.Products.Count(p => p.SellerVendorId == v.Id && p.IsActive && (!p.IsPerishable || !p.ExpiresAt.HasValue || p.ExpiresAt > DateTime.UtcNow)),
            StockUnits = db.Products.Where(p => p.SellerVendorId == v.Id).Sum(p => (int?)p.StockQuantity) ?? 0,
            Followers = db.StoreFollows.Count(f => f.StoreId == v.Id) }).ToListAsync(ct));

    [HttpGet("{id:int}/products")]
    public async Task<IActionResult> Products(int id, CancellationToken ct)
    {
        if (!await MyStores.AnyAsync(v => v.Id == id, ct)) return NotFound();
        return Ok(await db.Products.AsNoTracking().Where(p => p.SellerVendorId == id)
            .Select(p => new { p.Id, p.Name, p.Price, p.StockQuantity, p.IsActive, p.SKU,
                ImageUrl = p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).Select(i => i.ImageUrl).FirstOrDefault() }).ToListAsync(ct));
    }

    [HttpGet("{id:int}/sales")]
    public async Task<IActionResult> Sales(int id, CancellationToken ct)
    {
        if (!await MyStores.AnyAsync(v => v.Id == id, ct)) return NotFound();
        var sales = db.Set<OrderItem>().AsNoTracking().Where(i => i.SellerVendorId == id && i.Order.PaymentStatus == "Paid"
            && i.Order.Status != "Cancelled" && i.Order.Status != "Refunded");
        return Ok(new {
            PaidOrders = await sales.Select(i => i.OrderId).Distinct().CountAsync(ct),
            Units = await sales.SumAsync(i => (int?)i.Quantity, ct) ?? 0,
            ItemSubtotal = await sales.SumAsync(i => (decimal?)i.LineTotal, ct) ?? 0,
            Note = "Paid product subtotal before order discounts, delivery fees and commissions. Includes orders attributed to this store at checkout; earlier orders without seller attribution are excluded."
        });
    }

    [HttpPut("{id:int}/profile")]
    public async Task<IActionResult> Profile(int id, VendorProfileRequest request, CancellationToken ct)
    {
        var store = await MyStores.SingleOrDefaultAsync(v => v.Id == id, ct);
        if (store is null) return NotFound();
        store.BusinessName = request.BusinessName.Trim(); store.Description = request.Description?.Trim();
        store.Phone = request.Phone.Trim(); store.Address = request.Address?.Trim(); store.District = request.District?.Trim();
        store.LogoUrl = request.LogoUrl?.Trim(); store.BannerUrl = request.BannerUrl?.Trim(); store.WebsiteUrl = request.WebsiteUrl?.Trim();
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:int}/images"), RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Upload(int id, IFormFile file, [FromServices] IWebHostEnvironment environment,
        [FromServices] IConfiguration configuration, CancellationToken ct)
    {
        if (!await MyStores.AnyAsync(v => v.Id == id, ct)) return NotFound();
        var image = await ImageFile.ReadAsync(file);
        var directory = Path.GetFullPath(configuration["Media:ImageDirectory"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "uploads", "images"));
        Directory.CreateDirectory(directory);
        var name = Guid.NewGuid().ToString("N") + image.Extension;
        await System.IO.File.WriteAllBytesAsync(Path.Combine(directory, name), image.Data, ct);
        return Ok(new { ImageUrl = "/api/media/images/" + name });
    }
}

public sealed class VendorProfileRequest : IValidatableObject
{
    [Required, StringLength(150)] public string BusinessName { get; set; } = "";
    [Required, StringLength(20)] public string Phone { get; set; } = "";
    [StringLength(250)] public string? Address { get; set; }
    [StringLength(100)] public string? District { get; set; }
    [StringLength(2000)] public string? Description { get; set; }
    [StringLength(2048)] public string? LogoUrl { get; set; }
    [StringLength(2048)] public string? BannerUrl { get; set; }
    [StringLength(2048)] public string? WebsiteUrl { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext context) => new CreateVendorRequest {
        LogoUrl = LogoUrl, BannerUrl = BannerUrl, WebsiteUrl = WebsiteUrl
    }.Validate(context);
}

[ApiController, Route("api/admin/vendors/{id:int}"), Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VendorStoreManagementController(ApplicationDbContext db, IPasswordHasher<User> hasher) : ControllerBase
{
    [HttpGet("seller-products")]
    public async Task<IActionResult> Products(int id, CancellationToken ct) => Ok(await db.Products.AsNoTracking()
        .Where(p => p.SellerVendorId == id).Select(p => new { p.Id, p.Name, p.StockQuantity, p.Price, p.IsActive }).ToListAsync(ct));

    [HttpPut("seller-products/{productId:int}")]
    public async Task<IActionResult> Assign(int id, int productId, CancellationToken ct)
    {
        if (!await db.Vendors.AnyAsync(v => v.Id == id && v.IsActive, ct)) return NotFound();
        var product = await db.Products.FindAsync(new object[] { productId }, ct);
        if (product is null) return NotFound();
        if (product.SellerVendorId.HasValue && product.SellerVendorId != id)
            return Conflict(new { message = "This product belongs to another store. Remove it from that store before reassigning it." });
        product.SellerVendorId = id; await db.SaveChangesAsync(ct); return NoContent();
    }

    [HttpDelete("seller-products/{productId:int}")]
    public async Task<IActionResult> Remove(int id, int productId, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == productId && p.SellerVendorId == id, ct);
        if (product is null) return NotFound();
        product.SellerVendorId = null; await db.SaveChangesAsync(ct); return NoContent();
    }

    [HttpGet("accounts")]
    public async Task<IActionResult> Accounts(int id, CancellationToken ct) => Ok(await db.VendorUserAccesses.AsNoTracking()
        .Where(a => a.VendorId == id).Select(a => new { a.UserId, a.User.FullName, a.User.Email, a.IsActive }).ToListAsync(ct));

    [HttpPost("accounts")]
    public async Task<IActionResult> Account(int id, VendorAccountRequest request, CancellationToken ct)
    {
        if (!await db.Vendors.AnyAsync(v => v.Id == id && v.IsActive, ct)) return NotFound();
        var normalized = request.Email.Trim().ToUpperInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => EF.Property<string>(u, "NormalizedEmail") == normalized, ct);
        if (user is not null && (user.Role != "Vendor" || !user.IsActive))
            return Conflict(new { message = "This email belongs to another account type or an inactive account. Use a vendor account." });
        if (user is null) {
            if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 10)
                return BadRequest(new { message = "A new vendor login needs a password of at least 10 characters." });
            user = new User { FullName = request.FullName.Trim(), Email = request.Email.Trim(), Role = "Vendor" };
            user.PasswordHash = hasher.HashPassword(user, request.Password);
            db.Users.Add(user);
        }
        var link = user.Id > 0 ? await db.VendorUserAccesses.SingleOrDefaultAsync(a => a.UserId == user.Id && a.VendorId == id, ct) : null;
        if (link is null) db.VendorUserAccesses.Add(new VendorUserAccess { User = user, VendorId = id });
        else link.IsActive = true;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 }) {
            return Conflict(new { message = "This account was just created. Retry to link the existing vendor account." });
        }
        return Ok(new { user.Id, user.FullName, user.Email });
    }
}

public sealed class VendorAccountRequest
{
    [Required, StringLength(100)] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(255)] public string Email { get; set; } = "";
    [StringLength(128)] public string? Password { get; set; }
}
