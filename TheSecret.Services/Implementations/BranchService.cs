using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Branches;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class BranchService(ApplicationDbContext db, TimeProvider clock) : IBranchService
{
    public async Task<IReadOnlyList<Branch>> GetAllAsync(bool admin = false) => await db.Branches.AsNoTracking()
        .Where(b => admin || b.IsActive && (b.AllowPickup || b.AllowDelivery)).OrderBy(b => b.Name).ThenBy(b => b.Id).ToListAsync();

    public async Task<IReadOnlyList<Branch>> GetEligibleAsync(int userId, int? productId, bool pickup)
    {
        var quantities = productId.HasValue ? new Dictionary<int, int> { [productId.Value] = 1 }
            : await db.CartItems.Where(i => i.Cart.UserId == userId).GroupBy(i => i.ProductId)
                .Select(g => new { ProductId = g.Key, Quantity = g.Sum(i => i.Quantity) }).ToDictionaryAsync(i => i.ProductId, i => i.Quantity);
        if (quantities.Count == 0) throw ApiException.Invalid("Your cart is empty.");
        var store = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1);
        if (store is { IsStoreOpen: false } || (pickup ? store is not { IsPickupEnabled: true } : store is { IsDeliveryEnabled: false })) return [];
        var ids = quantities.Keys.ToArray();
        var rows = await Rows(false).Include(b => b.Branch).Where(b => ids.Contains(b.ProductId)
            && (pickup ? b.Branch.AllowPickup && b.AllowPickup : b.Branch.AllowDelivery && b.AllowHomeDelivery)).ToListAsync();
        return rows.Where(b => b.AvailableStockQuantity >= quantities[b.ProductId]).GroupBy(b => b.BranchId)
            .Where(g => g.Count() == quantities.Count).Select(g => g.First().Branch).OrderBy(b => b.Name).ToList();
    }

    public async Task<Branch> SaveAsync(int? id, BranchRequest request)
    {
        BranchInventory.Validate(request);
        var branch = id.HasValue ? await db.Branches.FindAsync(id.Value) : new Branch();
        if (branch is null) throw ApiException.Missing("Branch not found.");
        var district = SriLankaDistricts.Normalize(request.District);
        if (!string.IsNullOrWhiteSpace(request.District) && district is null)
            throw ApiException.Invalid("Choose a valid Sri Lankan district.");
        district ??= SriLankaDistricts.Normalize(request.City);
        var code = request.Code.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code))
        {
            var prefix = district is not null ? SriLankaDistricts.Codes[district] : "BR";
            code = prefix;
            var suffix = 2;
            while (await db.Branches.AnyAsync(b => b.Code == code && b.Id != (id ?? 0)))
                code = $"{prefix}-{suffix++}";
        }
        branch.District = district;
        if (await db.Branches.AnyAsync(b => b.Code == code && b.Id != (id ?? 0))) throw ApiException.Conflict("Branch code is already in use.");
        branch.Name = request.Name.Trim(); branch.Code = code; branch.City = request.City.Trim();
        branch.Address = request.Address.Trim(); branch.Phone = request.Phone?.Trim();
        branch.IsActive = request.IsActive; branch.AllowPickup = request.AllowPickup; branch.AllowDelivery = request.AllowDelivery;
        branch.Latitude = request.Latitude; branch.Longitude = request.Longitude;
        branch.OpeningTime = request.OpeningTime; branch.ClosingTime = request.ClosingTime;
        if (!id.HasValue) { branch.CreatedAt = clock.GetUtcNow().UtcDateTime; db.Branches.Add(branch); }
        await db.SaveChangesAsync();
        return branch;
    }

    private IQueryable<BranchProduct> Rows(bool admin)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return db.BranchProducts.AsNoTracking().Where(b => admin || b.Branch.IsActive && b.Product.IsActive
            && b.Product.Price > 0 && b.IsAvailable && b.StockQuantity > b.ReservedQuantity
            && (b.Branch.AllowPickup && b.AllowPickup || b.Branch.AllowDelivery && b.AllowHomeDelivery)
            && (!b.Product.IsPerishable || !b.Product.ExpiresAt.HasValue || b.Product.ExpiresAt > now));
    }

    private static IQueryable<BranchProductResponse> Project(IQueryable<BranchProduct> rows) => rows.Select(b => new BranchProductResponse(
        b.Id, b.BranchId, b.Branch.Name, b.Branch.Code, b.Branch.City, b.Branch.Address,
        b.ProductId, b.Product.Name, b.StockQuantity, b.ReservedQuantity, b.StockQuantity - b.ReservedQuantity,
        b.IsAvailable, b.Branch.AllowPickup && b.AllowPickup, b.Branch.AllowDelivery && b.AllowHomeDelivery, b.PreparationHours));

    public async Task<IReadOnlyList<BranchProductResponse>> GetProductBranchesAsync(int productId, bool admin = false) =>
        await Project(Rows(admin).Where(b => b.ProductId == productId).OrderBy(b => b.BranchId)).ToListAsync();

    public async Task<IReadOnlyList<BranchProductResponse>> GetBranchProductsAsync(int branchId) =>
        await Project(Rows(false).Where(b => b.BranchId == branchId).OrderBy(b => b.ProductId)).ToListAsync();

    public async Task<IReadOnlyList<BranchProductResponse>> SetProductBranchesAsync(int productId, IReadOnlyList<BranchProductRequest> requests, bool replace)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var product = await CommerceLocks.ProductAsync(db, productId);
        if (!replace && await db.BranchProducts.AnyAsync(b => b.ProductId == productId && requests.Select(r => r.BranchId).Contains(b.BranchId)))
            throw ApiException.Conflict("Product is already assigned to a requested branch. Use PATCH or PUT to update it.");
        BranchInventory.SetAssignments(db, product, requests, replace);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return await GetProductBranchesAsync(productId, true);
    }

    public async Task<BranchProductResponse> UpdateProductBranchAsync(int productId, int branchId, UpdateBranchProductRequest request)
    {
        BranchInventory.Validate(request);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var product = await CommerceLocks.ProductAsync(db, productId);
        var row = await db.BranchProducts.SingleOrDefaultAsync(b => b.ProductId == productId && b.BranchId == branchId)
            ?? throw ApiException.Missing("Branch assignment not found.");
        BranchInventory.SetAssignments(db, product, [new BranchProductRequest {
            BranchId = branchId, StockQuantity = request.StockQuantity ?? row.StockQuantity,
            IsAvailable = request.IsAvailable ?? row.IsAvailable, AllowPickup = request.AllowPickup ?? row.AllowPickup,
            AllowHomeDelivery = request.AllowHomeDelivery ?? row.AllowHomeDelivery, PreparationHours = request.PreparationHours ?? row.PreparationHours
        }], false);
        await db.SaveChangesAsync(); await transaction.CommitAsync();
        return (await GetProductBranchesAsync(productId, true)).Single(b => b.BranchId == branchId);
    }

    public async Task RemoveProductBranchAsync(int productId, int branchId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var product = await CommerceLocks.ProductAsync(db, productId);
        await db.Entry(product).Collection(p => p.BranchProducts).LoadAsync();
        var row = product.BranchProducts.SingleOrDefault(b => b.BranchId == branchId)
            ?? throw ApiException.Missing("Branch assignment not found.");
        if (await db.OrderItems.AnyAsync(i => i.BranchProductId == row.Id))
            throw ApiException.Conflict("An order references this assignment. Disable its availability instead.");
        product.BranchProducts.Remove(row); db.BranchProducts.Remove(row); BranchInventory.Sync(product);
        await db.SaveChangesAsync(); await transaction.CommitAsync();
    }

    public async Task<int> BackfillLegacyAsync(int branchId, LegacyBranchBackfillRequest request)
    {
        BranchInventory.Validate(request);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == branchId && b.IsActive)
            ?? throw ApiException.Invalid("Choose an existing active branch for the transfer.");
        var ids = request.ProductIds?.Distinct().Order().ToArray() ?? await db.Products.AsNoTracking()
            .Where(p => !p.BranchInventoryEnabled).OrderBy(p => p.Id).Select(p => p.Id).ToArrayAsync();
        var count = 0;
        foreach (var id in ids)
        {
            var product = await CommerceLocks.ProductAsync(db, id);
            if (product.BranchInventoryEnabled) continue;
            // Inactive products also need a data-preserving transfer; keep them unavailable.
            var pending = await db.OrderItems.Where(i => i.ProductId == id && i.BranchProductId == null
                && i.Order.Status != "Cancelled" && i.Order.Status != "Delivered").SumAsync(i => (long)i.Quantity);
            var stock = (long)product.StockQuantity + pending;
            if (stock > int.MaxValue) throw ApiException.Conflict("Transferred stock exceeds the supported inventory limit.");
            var wasActive = product.IsActive;
            product.IsActive = true;
            BranchInventory.SetAssignments(db, product, [new BranchProductRequest { BranchId = branchId,
                StockQuantity = (int)stock, IsAvailable = wasActive }], false);
            product.IsActive = wasActive;
            count++;
        }
        await db.SaveChangesAsync(); await transaction.CommitAsync();
        return count;
    }
}
