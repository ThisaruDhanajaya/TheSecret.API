using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Branches;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

// All inventory writers take the existing Product UPDLOCK inside a transaction first.
// This also serializes edits, backfills, reservations, cancellation and completion.
internal static class BranchInventory
{
    public static void Validate(object request)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, true))
            throw ApiException.Invalid(string.Join(" ", errors.Select(e => e.ErrorMessage)));
    }

    public static void SetAssignments(ApplicationDbContext db, Product product,
        IReadOnlyList<BranchProductRequest> requests, bool replace, bool creating = false)
    {
        foreach (var request in requests) Validate(request);
        if (requests.Count > 100 || requests.Select(r => r.BranchId).Distinct().Count() != requests.Count)
            throw ApiException.Invalid("Choose at most 100 distinct branches.");
        if (!product.IsActive && requests.Count > 0) throw ApiException.Conflict("Activate the product before assigning branch inventory.");
        var ids = requests.Select(r => r.BranchId).ToArray();
        if (db.Branches.Count(b => ids.Contains(b.Id) && b.IsActive) != ids.Length)
            throw ApiException.Invalid("Choose existing active branches.");
        if (!creating) db.Entry(product).Collection(p => p.BranchProducts).Load();
        var old = product.BranchProducts.ToList();
        var removed = replace ? old.Where(b => !ids.Contains(b.BranchId)).ToList() : [];
        var removedIds = removed.Select(b => b.Id).ToArray();
        if (db.OrderItems.Any(i => i.BranchProductId.HasValue && removedIds.Contains(i.BranchProductId.Value)))
            throw ApiException.Conflict("An assignment is referenced by orders. Disable its availability instead of removing it.");

        var legacyItems = !creating && !product.BranchInventoryEnabled
            ? db.OrderItems.Include(i => i.Order).Where(i => i.ProductId == product.Id && i.BranchProductId == null).ToList() : [];
        var reserved = legacyItems.Where(i => i.Order.Status is not ("Delivered" or "Cancelled")).Sum(i => (long)i.Quantity);
        if (!creating && !product.BranchInventoryEnabled && requests.Count > 0
            && (requests.Count != 1 || requests[0].StockQuantity != (long)product.StockQuantity + reserved))
            throw ApiException.Conflict("First transfer existing inventory into one branch without changing quantities. Use the branch legacy-backfill endpoint, then assign additional branches.");
        foreach (var request in requests)
        {
            var row = old.SingleOrDefault(b => b.BranchId == request.BranchId);
            if (row is null)
            {
                row = new BranchProduct { BranchId = request.BranchId, Product = product };
                product.BranchProducts.Add(row);
                if (!creating && !product.BranchInventoryEnabled)
                {
                    row.ReservedQuantity = checked((int)reserved);
                    foreach (var item in legacyItems) item.BranchProduct = row;
                }
            }
            if (request.StockQuantity < row.ReservedQuantity)
                throw ApiException.Conflict($"Branch {request.BranchId} has {row.ReservedQuantity} reserved units; stock cannot be lower than reservations.");
            row.StockQuantity = request.StockQuantity;
            row.IsAvailable = request.IsAvailable;
            row.AllowPickup = request.AllowPickup;
            row.AllowHomeDelivery = request.AllowHomeDelivery;
            row.PreparationHours = request.PreparationHours;
        }
        foreach (var row in removed) { product.BranchProducts.Remove(row); db.BranchProducts.Remove(row); }
        if (requests.Count > 0 || product.BranchInventoryEnabled) product.BranchInventoryEnabled = true;
        if (product.BranchInventoryEnabled) Sync(product);
    }

    public static void Sync(Product product)
    {
        var available = product.BranchProducts.Sum(b => (long)b.StockQuantity - b.ReservedQuantity);
        if (available > int.MaxValue) throw ApiException.Invalid("Combined available branch stock exceeds the supported inventory limit.");
        product.StockQuantity = checked((int)available);
    }

    public static async Task<Branch?> SelectBranchAsync(ApplicationDbContext db, int? branchId, bool pickup)
    {
        if (!branchId.HasValue) return null;
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == branchId.Value);
        if (branch is null || !branch.IsActive) throw ApiException.Conflict("Choose an active fulfillment branch.");
        if (pickup ? !branch.AllowPickup : !branch.AllowDelivery)
            throw ApiException.Conflict(pickup ? "Pickup is disabled at this branch." : "Home delivery is disabled at this branch.");
        return branch;
    }

    public static async Task<BranchProduct?> ReserveAsync(ApplicationDbContext db, Product product, Branch? branch, bool pickup, int quantity)
    {
        if (quantity is < 1 or > 100) throw ApiException.Invalid("Quantity must be between 1 and 100.");
        if (branch is null)
        {
            if (product.BranchInventoryEnabled) throw ApiException.Invalid("Select one branch that can fulfill every product in this order.");
            if (product.StockQuantity < quantity) throw ApiException.Conflict("Insufficient stock.");
            product.StockQuantity -= quantity;
            return null;
        }
        await db.Entry(product).Collection(p => p.BranchProducts).LoadAsync();
        var row = product.BranchProducts.SingleOrDefault(b => b.BranchId == branch.Id);
        if (!product.BranchInventoryEnabled || row is null || !row.IsAvailable || row.AvailableStockQuantity < quantity)
            throw ApiException.Conflict("The selected branch cannot fulfill every product or has insufficient stock. Choose another branch or split the order.");
        if (pickup ? !row.AllowPickup : !row.AllowHomeDelivery)
            throw ApiException.Conflict(pickup ? "Pickup is disabled for a product at this branch." : "Home delivery is disabled for a product at this branch.");
        row.ReservedQuantity = checked(row.ReservedQuantity + quantity);
        Sync(product);
        return row;
    }

    public static void Snapshot(Order order, Branch? branch, bool pickup)
    {
        order.Fulfillment = pickup ? "Pickup" : "Delivery";
        if (branch is null) return;
        order.BranchId = branch.Id;
        order.BranchName = branch.Name;
        order.BranchCode = branch.Code;
        order.BranchAddress = branch.Address;
    }

    public static DateTime? PickupTime(DateTime? requestedAt, int preparationHours)
    {
        var now = DateTime.UtcNow;
        if (!requestedAt.HasValue) return preparationHours == 0 ? null : now.AddHours(preparationHours);
        if (requestedAt.Value.Kind == DateTimeKind.Unspecified)
            throw ApiException.Invalid("Pickup time must include a UTC Z or timezone offset.");
        var time = requestedAt.Value.ToUniversalTime();
        if (time <= now || time < now.AddHours(preparationHours) || time > now.AddDays(180))
            throw ApiException.Invalid("Pickup time must respect branch preparation time and be within the next 180 days.");
        return time;
    }

    public static async Task ReleaseAsync(ApplicationDbContext db, Order order, bool completed)
    {
        var items = await db.OrderItems.Where(i => i.OrderId == order.Id).OrderBy(i => i.ProductId).ToListAsync();
        foreach (var item in items)
        {
            var product = await CommerceLocks.ProductAsync(db, item.ProductId);
            if (!completed && item.ProductVariantId is int variantId)
            {
                var variant = await db.ProductVariants.FindAsync(variantId) ?? throw ApiException.Conflict("Ordered variant could not be found.");
                variant.StockQuantity = checked(variant.StockQuantity + item.Quantity);
            }
            if (item.BranchProductId is not int assignmentId)
            {
                if (!completed)
                {
                    if (product.BranchInventoryEnabled) throw ApiException.Conflict("Legacy reservation needs an inventory backfill before cancellation.");
                    product.StockQuantity = checked(product.StockQuantity + item.Quantity);
                }
                continue;
            }
            await db.Entry(product).Collection(p => p.BranchProducts).LoadAsync();
            var row = product.BranchProducts.Single(b => b.Id == assignmentId);
            if (row.ReservedQuantity < item.Quantity) throw ApiException.Conflict("Reserved branch stock is inconsistent; contact the administrator.");
            row.ReservedQuantity -= item.Quantity;
            if (completed) row.StockQuantity -= item.Quantity;
            Sync(product);
        }
    }
}
