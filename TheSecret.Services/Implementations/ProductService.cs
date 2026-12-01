using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using System.Linq.Expressions;
using System.ComponentModel.DataAnnotations;
using TheSecret.Models.DTOs.Products;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class ProductService(ApplicationDbContext db, TimeProvider clock) : IProductService
{
    // Project metadata only; uploaded binary data is served through its content endpoint.
    private static Expression<Func<Product, ProductResponse>> Response(DateTime now) => product => new ProductResponse
    {
        Id = product.Id, SellerVendorId = product.SellerVendorId, Name = product.Name, Description = product.Description, Price = product.Price,
        StockQuantity = product.StockQuantity, CategoryId = product.CategoryId, SKU = product.SKU,
        BranchInventoryEnabled = product.BranchInventoryEnabled,
        SubCategoryId = product.SubCategoryId, ProductTypeId = product.ProductTypeId,
        HasVariants = product.HasVariants, IsActive = product.IsActive, IsCustomizable = product.IsCustomizable,
        IsFeatured = product.IsFeatured, FeaturedOrder = product.FeaturedOrder,
        IsPerishable = product.IsPerishable,
        ManufacturedAt = Utc(product.ManufacturedAt), ExpiresAt = Utc(product.ExpiresAt),
        CreatedAt = DateTime.SpecifyKind(product.CreatedAt, DateTimeKind.Utc), UpdatedAt = Utc(product.UpdatedAt),
        IsExpired = product.IsPerishable && product.ExpiresAt.HasValue && product.ExpiresAt.Value <= now,
        IsDealOfWeek = product.IsDealOfWeek, DealPrice = product.DealPrice,
        DealStartDate = Utc(product.DealStartDate), DealEndDate = Utc(product.DealEndDate),
        IsCurrentlyDeal = ProductPricing.IsDealActive(product, now), EffectivePrice = ProductPricing.UnitPrice(product, now),
        DiscountPercentage = ProductPricing.DiscountPercentage(product, now),
        Images = product.Images.OrderBy(image => image.SortOrder).ThenBy(image => image.Id).Select(image => new ProductImageResponse
        { Id = image.Id, ProductId = image.ProductId, ImageUrl = image.ImageUrl, IsPrimary = image.IsPrimary, SortOrder = image.SortOrder }).ToList()
    };
    public IReadOnlyList<ProductResponse> GetAll(int? branchId = null, bool availableOnly = false)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var query = branchId.HasValue ? Sellable(now).Where(p => p.BranchProducts.Any(b => b.BranchId == branchId
            && b.Branch.IsActive && b.IsAvailable && b.StockQuantity > b.ReservedQuantity
            && (b.Branch.AllowPickup && b.AllowPickup || b.Branch.AllowDelivery && b.AllowHomeDelivery)))
            : availableOnly ? Sellable(now) : db.Products.AsNoTracking();
        return query.OrderBy(p => p.Id).Select(Response(now)).ToList();
    }
    public ProductResponse? GetById(int id, bool availableOnly = false)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return (availableOnly ? Sellable(now) : db.Products.AsNoTracking()).Where(p => p.Id == id).Select(Response(now)).SingleOrDefault();
    }

    public ProductResponse Create(ProductRequest request)
    {
        using var transaction = db.Database.BeginTransaction();
        Validate(request);
        var product = new Product { CreatedAt = clock.GetUtcNow().UtcDateTime };
        Apply(product, request);
        if (!string.IsNullOrWhiteSpace(request.ImageUrl))
            product.Images.Add(new ProductImage { ImageUrl = request.ImageUrl.Trim(), IsPrimary = true });
        db.Products.Add(product);
        if (request.Branches is not null)
        {
            BranchInventory.SetAssignments(db, product, request.Branches, true, creating: true);
            if (request.StockQuantity.HasValue && request.StockQuantity != product.StockQuantity)
                throw ApiException.Invalid("StockQuantity must match total available branch stock, or be omitted.");
        }
        else product.StockQuantity = request.StockQuantity ?? 0;
        db.SaveChanges();
        transaction.Commit();
        return GetById(product.Id)!;
    }

    public ProductResponse? Update(int id, ProductRequest request)
    {
        using var transaction = db.Database.BeginTransaction();
        var product = db.Products.FromSqlInterpolated($"SELECT * FROM [Products] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}").SingleOrDefault();
        if (product is null) return null;
        Validate(request);
        if (product.BranchInventoryEnabled && request.StockQuantity.HasValue && request.StockQuantity != product.StockQuantity)
            throw ApiException.Conflict("Stock is managed per branch. Update branch assignments instead of global StockQuantity.");
        Apply(product, request);
        if (request.Branches is not null) BranchInventory.SetAssignments(db, product, request.Branches, true);
        else if (!product.BranchInventoryEnabled && request.StockQuantity.HasValue) product.StockQuantity = request.StockQuantity.Value;
        product.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        if (request.ImageUrl is not null)
        {
            var primary = db.ProductImages.SingleOrDefault(image => image.ProductId == id && image.IsPrimary);
            var url = request.ImageUrl.Trim();
            if (url.Length == 0) { if (primary is not null) db.ProductImages.Remove(primary); }
            else if (primary is not null && primary.ImageUrl != url)
            {
                primary.ImageUrl = url; primary.Data = null; primary.ContentType = null;
            }
            else if (primary is null)
            {
                if (db.ProductImages.Count(image => image.ProductId == id) >= ProductImageService.MaximumImages)
                    throw ApiException.Conflict("Maximum 6 images allowed per product.");
                db.ProductImages.Add(new ProductImage { ProductId = id, ImageUrl = url, IsPrimary = true,
                    SortOrder = (db.ProductImages.Where(image => image.ProductId == id).Max(image => (int?)image.SortOrder) ?? -1) + 1 });
            }
        }
        db.SaveChanges();
        transaction.Commit();
        return GetById(id);
    }

    public bool Delete(int id)
    {
        var product = db.Products.Find(id);
        if (product is null) return false;
        if (db.OrderItems.Any(item => item.ProductId == id) || db.CartItems.Any(item => item.ProductId == id)
            || db.ProductReviews.Any(review => review.ProductId == id) || db.BranchProducts.Any(b => b.ProductId == id))
            throw ApiException.Conflict("Product is in use. Set isActive to false instead of deleting it.");
        db.Products.Remove(product);
        db.SaveChanges();
        return true;
    }

    private void Validate(ProductRequest request)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true))
            throw ApiException.Invalid(string.Join(" ", errors.Select(error => error.ErrorMessage)));
        if (!db.Categories.Any(category => category.Id == request.CategoryId && category.IsActive))
            throw ApiException.Invalid("Choose an existing active category.");
        if (string.IsNullOrWhiteSpace(request.SKU)) throw ApiException.Invalid("SKU is required.");
        if (request.SubCategoryId.HasValue && !db.SubCategories.Any(s => s.Id == request.SubCategoryId
            && s.CategoryId == request.CategoryId && s.IsActive))
            throw ApiException.Invalid("Choose an active subcategory belonging to the selected category.");
        if (request.ProductTypeId.HasValue && (!request.SubCategoryId.HasValue || !db.ProductTypes.Any(t =>
            t.Id == request.ProductTypeId && t.SubCategoryId == request.SubCategoryId && t.IsActive)))
            throw ApiException.Invalid("Choose an active product type belonging to the selected subcategory.");
    }

    private static void Apply(Product product, ProductRequest request)
    {
        product.Name = request.Name.Trim();
        product.Description = request.Description?.Trim();
        product.Price = request.Price;
        product.CategoryId = request.CategoryId;
        product.SubCategoryId = request.SubCategoryId;
        product.ProductTypeId = request.ProductTypeId;
        product.SKU = request.SKU.Trim().ToUpperInvariant();
        product.IsCustomizable = request.IsCustomizable;
        product.IsActive = request.IsActive;
        product.IsPerishable = request.IsPerishable;
        product.ManufacturedAt = request.IsPerishable ? Utc(request.ManufacturedAt) : null;
        product.ExpiresAt = request.IsPerishable ? Utc(request.ExpiresAt) : null;
        product.IsDealOfWeek = request.IsDealOfWeek;
        product.DealPrice = request.DealPrice;
        product.DealStartDate = Utc(request.DealStartDate);
        product.DealEndDate = Utc(request.DealEndDate);
    }

    private static DateTime? Utc(DateTime? value) => value.HasValue ? ProductRequest.Utc(value.Value) : null;

    public async Task<IReadOnlyList<ProductResponse>> GetWeeklyDealsAsync(int limit = 12)
    {
        if (limit is < 1 or > 50) throw ApiException.Invalid("Limit must be between 1 and 50.");
        var now = clock.GetUtcNow().UtcDateTime;
        return await Sellable(now).Where(product => product.IsDealOfWeek && product.DealPrice > 0m && product.DealPrice < product.Price
            && (!product.DealStartDate.HasValue || product.DealStartDate <= now)
            && (!product.DealEndDate.HasValue || product.DealEndDate > now))
            .OrderBy(product => product.DealEndDate).ThenBy(product => product.Id).Take(limit).Select(Response(now)).ToListAsync();
    }

    public async Task<IReadOnlyList<ProductResponse>> GetTopSellingAsync(int limit = 8, int days = 30)
    {
        if (limit is < 1 or > 50 || days is < 1 or > 365) throw ApiException.Invalid("Limit must be 1–50 and days must be 1–365.");
        var now = clock.GetUtcNow().UtcDateTime;
        var startDate = now.AddDays(-days);
        var currency = await db.StoreSettings.AsNoTracking().Where(setting => setting.Id == 1).Select(setting => setting.Currency).SingleOrDefaultAsync() ?? "LKR";
        var sellable = Sellable(now);
        var ranking = await (from item in db.OrderItems.AsNoTracking()
            join order in db.Orders on item.OrderId equals order.Id
            where order.CreatedAt >= startDate && order.CreatedAt <= now && order.Status != "Cancelled" && item.Quantity > 0
                && db.Payments.Any(payment => payment.OrderId == order.Id && payment.Status == "Paid" && payment.Currency == currency)
                && sellable.Any(product => product.Id == item.ProductId)
            group item by item.ProductId into sales
            select new { ProductId = sales.Key, QuantitySold = sales.Sum(item => (long)item.Quantity) })
            .OrderByDescending(sales => sales.QuantitySold).ThenBy(sales => sales.ProductId).Take(limit).ToListAsync();
        if (ranking.Count == 0)
        {
            return await sellable.OrderByDescending(product => product.CreatedAt)
                .ThenBy(product => product.Id)
                .Take(limit)
                .Select(Response(now))
                .ToListAsync();
        }
        var ids = ranking.Select(sales => sales.ProductId).ToArray();
        var products = await sellable.Where(product => ids.Contains(product.Id)).Select(Response(now)).ToDictionaryAsync(product => product.Id);
        return ranking.Where(sales => products.ContainsKey(sales.ProductId)).Select(sales =>
        {
            var product = products[sales.ProductId]; product.QuantitySold = sales.QuantitySold; return product;
        }).ToList();
    }

    private IQueryable<Product> Sellable(DateTime now) => db.Products.AsNoTracking().Where(product => product.IsActive && product.Price > 0 && product.StockQuantity > 0
        && (!product.SellerVendorId.HasValue || db.Vendors.Any(v => v.Id == product.SellerVendorId && v.IsActive))
        && (!product.BranchInventoryEnabled || product.BranchProducts.Any(b => b.Branch.IsActive && b.IsAvailable && b.StockQuantity > b.ReservedQuantity
            && (b.Branch.AllowPickup && b.AllowPickup || b.Branch.AllowDelivery && b.AllowHomeDelivery)))
        && (!product.IsPerishable || !product.ExpiresAt.HasValue || product.ExpiresAt > now));

    public async Task<IReadOnlyList<ProductResponse>> GetFeaturedAsync(int limit = 12)
    {
        if (limit is < 1 or > 50) throw ApiException.Invalid("Limit must be between 1 and 50.");
        var now = clock.GetUtcNow().UtcDateTime;
        var featured = await Sellable(now).Where(product => product.IsFeatured)
            .OrderBy(product => product.FeaturedOrder).ThenBy(product => product.Id)
            .Take(limit).Select(Response(now)).ToListAsync();
        if (featured.Count == 0)
        {
            featured = await Sellable(now)
                .OrderByDescending(product => product.CreatedAt)
                .ThenBy(product => product.Id)
                .Take(limit).Select(Response(now)).ToListAsync();
        }
        return featured;
    }

    public async Task<ProductResponse?> UpdateFeaturedAsync(int id, UpdateFeaturedRequest request)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true))
            throw ApiException.Invalid(string.Join(" ", errors.Select(error => error.ErrorMessage)));
        await using var transaction = await db.Database.BeginTransactionAsync();
        var product = await db.Products.FromSqlInterpolated($"SELECT * FROM [Products] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}").SingleOrDefaultAsync();
        if (product is null) return null;
        product.IsFeatured = request.IsFeatured;
        product.FeaturedOrder = request.FeaturedOrder;
        product.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return GetById(id);
    }
}
