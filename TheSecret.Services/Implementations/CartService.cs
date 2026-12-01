using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Cart;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class CartService(ApplicationDbContext db) : ICartService
{
    public Task<Cart?> GetCartAsync(int userId) => db.Carts.AsNoTracking().Include(cart => cart.Items)
        .SingleOrDefaultAsync(cart => cart.UserId == userId);

    public async Task<CartItem> AddItemAsync(int userId, AddCartItemRequest request)
    {
        if (request.Quantity is < 1 or > 100) throw ApiException.Invalid("Quantity must be between 1 and 100.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        await CommerceLocks.UserAsync(db, userId);
        var product = await CommerceLocks.ProductAsync(db, request.ProductId);
        var cart = await db.Carts.Include(cart => cart.Items).SingleOrDefaultAsync(cart => cart.UserId == userId);
        if (cart is null) { cart = new Cart { UserId = userId }; db.Carts.Add(cart); }
        var item = cart.Items.SingleOrDefault(item => item.ProductId == request.ProductId && item.ProductVariantId == request.ProductVariantId);
        var quantity = (item?.Quantity ?? 0) + request.Quantity;
        await Validate(product, quantity, request.ProductVariantId);
        if (item is null) { item = new CartItem { ProductId = request.ProductId, ProductVariantId = request.ProductVariantId, Quantity = quantity }; cart.Items.Add(item); }
        else item.Quantity = quantity;
        cart.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return item;
    }

    public async Task<bool> UpdateItemAsync(int userId, int itemId, int quantity)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await CommerceLocks.UserAsync(db, userId);
        var item = await db.CartItems.Include(item => item.Cart).SingleOrDefaultAsync(item => item.Id == itemId && item.Cart.UserId == userId);
        if (item is null) return false;
        await Validate(await CommerceLocks.ProductAsync(db, item.ProductId), quantity, item.ProductVariantId);
        item.Quantity = quantity;
        item.Cart.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task<bool> RemoveItemAsync(int userId, int itemId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await CommerceLocks.UserAsync(db, userId);
        var item = await db.CartItems.Include(item => item.Cart).SingleOrDefaultAsync(item => item.Id == itemId && item.Cart.UserId == userId);
        if (item is null) return false;
        item.Cart.UpdatedAt = DateTime.UtcNow;
        db.CartItems.Remove(item);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task ClearCartAsync(int userId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await CommerceLocks.UserAsync(db, userId);
        await db.CartItems.Where(item => item.Cart.UserId == userId).ExecuteDeleteAsync();
        await db.Carts.Where(cart => cart.UserId == userId).ExecuteUpdateAsync(update => update.SetProperty(cart => cart.UpdatedAt, DateTime.UtcNow));
        await transaction.CommitAsync();
    }

    private async Task Validate(Product product, int quantity, int? variantId)
    {
        if (quantity is < 1 or > 100) throw ApiException.Invalid("Quantity must be between 1 and 100.");
        await VariantCommerce.ResolveAsync(db, product, variantId, quantity);
        if (!product.IsActive || product.Price <= 0 || product.StockQuantity < quantity
            || (product.IsPerishable && product.ExpiresAt.HasValue && product.ExpiresAt <= DateTime.UtcNow))
            throw ApiException.Conflict("Product is unavailable or has insufficient stock.");
        if (product.BranchInventoryEnabled && !await db.BranchProducts.AnyAsync(b => b.ProductId == product.Id
            && b.Branch.IsActive && b.IsAvailable && (b.Branch.AllowDelivery && b.AllowHomeDelivery || b.Branch.AllowPickup && b.AllowPickup)
            && b.StockQuantity - b.ReservedQuantity >= quantity))
            throw ApiException.Conflict("No available branch has enough stock for this quantity.");
    }
}
