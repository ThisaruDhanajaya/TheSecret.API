using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public static class VariantCommerce
{
    // Callers hold the parent product lock before reserving stock.
    public static async Task<(ProductVariant? Variant, decimal Price, string? Label)> ResolveAsync(ApplicationDbContext db, Product product, int? variantId, int quantity)
    {
        if (!product.HasVariants)
        {
            if (variantId.HasValue) throw ApiException.Conflict("Variant choices are no longer enabled for this product.");
            return (null, ProductPricing.UnitPrice(product, DateTime.UtcNow), null);
        }
        if (!variantId.HasValue) throw ApiException.Conflict("Choose a color, size or variant for this product.");
        var variant = await db.ProductVariants.Include(v => v.Values).ThenInclude(v => v.OptionValue).ThenInclude(v => v.ProductOption)
            .SingleOrDefaultAsync(v => v.Id == variantId && v.ProductId == product.Id);
        if (variant is null || !variant.IsActive || variant.Price <= 0 || variant.StockQuantity < quantity)
            throw ApiException.Conflict("The selected variant is unavailable or has insufficient stock.");
        return (variant, variant.Price, variant.SKU + ": " + string.Join(", ", variant.Values.Select(v => v.OptionValue.ProductOption.Name + " " + v.OptionValue.Value)));
    }

    public static async Task SyncStockAsync(ApplicationDbContext db, int productId)
    {
        var product = await db.Products.FindAsync(productId);
        if (product is { HasVariants: true, BranchInventoryEnabled: false })
        {
            var total = await db.ProductVariants.Where(v => v.ProductId == productId && v.IsActive).SumAsync(v => (long)v.StockQuantity);
            if (total > int.MaxValue) throw new ArgumentException("Total variant stock is too large.");
            product.StockQuantity = (int)total;
            await db.SaveChangesAsync();
        }
    }
}
