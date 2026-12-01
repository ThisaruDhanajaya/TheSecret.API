using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Wishlist;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public class WishlistService : IWishlistService
{
    private readonly ApplicationDbContext _context;

    public WishlistService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<WishlistResponse>> GetAllAsync(int userId)
    {
        return await _context.Wishlists
            .AsNoTracking()
            .Where(w => w.UserId == userId)
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => new WishlistResponse
            {
                Id = w.Id,
                ProductId = w.ProductId,
                ProductName = w.Product.Name,
                SKU = w.Product.SKU,
                Description = w.Product.Description,
                Price = w.Product.Price,
                StockQuantity = w.Product.StockQuantity,
                ImageUrl = w.Product.Images.OrderByDescending(i => i.IsPrimary)
                    .ThenBy(i => i.SortOrder).ThenBy(i => i.Id)
                    .Select(i => i.ImageUrl).FirstOrDefault(),
                AddedAt = w.CreatedAt
            })
            .ToListAsync();
    }

    public async Task<WishlistResponse?> AddAsync(
        int userId, int productId)
    {
        var existing = await _context.Wishlists
            .Include(w => w.Product)
            .FirstOrDefaultAsync(w =>
                w.UserId == userId &&
                w.ProductId == productId);

        if (existing != null)
            return await MapResponseAsync(existing);

        var product = await _context.Products
            .FirstOrDefaultAsync(p =>
                p.Id == productId && p.IsActive);

        if (product == null)
            return null;

        var wishlist = new Wishlist
        {
            UserId = userId,
            ProductId = productId,
            Product = product
        };

        _context.Wishlists.Add(wishlist);
        await _context.SaveChangesAsync();

        return await MapResponseAsync(wishlist);
    }

    public async Task<bool> RemoveAsync(
        int userId, int productId)
    {
        var wishlist = await _context.Wishlists
            .FirstOrDefaultAsync(w =>
                w.UserId == userId &&
                w.ProductId == productId);

        if (wishlist == null)
            return false;

        _context.Wishlists.Remove(wishlist);
        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<bool> ExistsAsync(
        int userId, int productId)
    {
        return await _context.Wishlists
            .AnyAsync(w =>
                w.UserId == userId &&
                w.ProductId == productId);
    }

    private async Task<WishlistResponse> MapResponseAsync(Wishlist w)
    {
        return new WishlistResponse
        {
            Id = w.Id,
            ProductId = w.ProductId,
            ProductName = w.Product.Name,
            SKU = w.Product.SKU,
            Description = w.Product.Description,
            Price = w.Product.Price,
            StockQuantity = w.Product.StockQuantity,
            ImageUrl = await _context.ProductImages.AsNoTracking()
                .Where(i => i.ProductId == w.ProductId)
                .OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).ThenBy(i => i.Id)
                .Select(i => i.ImageUrl).FirstOrDefaultAsync(),
            AddedAt = w.CreatedAt
        };
    }
}
