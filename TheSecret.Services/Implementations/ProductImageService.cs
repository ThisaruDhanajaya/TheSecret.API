using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Products;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class ProductImageService(ApplicationDbContext db) : IProductImageService
{
    public const int MaximumImages = 6;
    public async Task<IReadOnlyList<ProductImageResponse>> GetAllAsync(int productId) =>
        await db.ProductImages.AsNoTracking().Where(image => image.ProductId == productId)
            .OrderBy(image => image.SortOrder).ThenBy(image => image.Id)
            .Select(image => new ProductImageResponse { Id = image.Id, ProductId = image.ProductId,
                ImageUrl = image.ImageUrl, IsPrimary = image.IsPrimary, SortOrder = image.SortOrder }).ToListAsync();

    public async Task<ProductImageContent?> GetContentAsync(int productId, int imageId)
    {
        var image = await db.ProductImages.AsNoTracking().Where(image => image.ProductId == productId && image.Id == imageId)
            .Select(image => new { image.Data, image.ContentType }).SingleOrDefaultAsync();
        return image?.Data is null || image.ContentType is null ? null : new(image.Data, image.ContentType);
    }

    public async Task<ProductImageResponse?> UploadAsync(int productId, IFormFile file)
    {
        var (data, contentType, _) = await ImageFile.ReadAsync(file);
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await db.Products.AnyAsync(product => product.Id == productId)) return null;
        await CommerceLocks.ProductAsync(db, productId);
        // Count after the product update lock: every image mutation uses the same lock.
        if (await db.ProductImages.CountAsync(image => image.ProductId == productId) >= MaximumImages)
            throw ApiException.Conflict("Maximum 6 images allowed per product.");
        var last = await db.ProductImages.Where(image => image.ProductId == productId).MaxAsync(image => (int?)image.SortOrder);
        var image = new ProductImage { ProductId = productId, Data = data, ContentType = contentType,
            IsPrimary = !await db.ProductImages.AnyAsync(image => image.ProductId == productId && image.IsPrimary),
            SortOrder = (last ?? -1) + 1 };
        db.ProductImages.Add(image);
        await db.SaveChangesAsync();
        image.ImageUrl = $"/api/products/{productId}/images/{image.Id}/content";
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Map(image);
    }

    public async Task<bool> SetPrimaryAsync(int productId, int imageId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await db.Products.AnyAsync(product => product.Id == productId)) return false;
        await CommerceLocks.ProductAsync(db, productId);
        if (!await db.ProductImages.AnyAsync(image => image.Id == imageId && image.ProductId == productId)) return false;
        await db.ProductImages.Where(image => image.ProductId == productId && image.IsPrimary)
            .ExecuteUpdateAsync(update => update.SetProperty(image => image.IsPrimary, false));
        await db.ProductImages.Where(image => image.Id == imageId && image.ProductId == productId)
            .ExecuteUpdateAsync(update => update.SetProperty(image => image.IsPrimary, true));
        await transaction.CommitAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int productId, int imageId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await db.Products.AnyAsync(product => product.Id == productId)) return false;
        await CommerceLocks.ProductAsync(db, productId);
        var image = await db.ProductImages.SingleOrDefaultAsync(image => image.ProductId == productId && image.Id == imageId);
        if (image is null) return false;
        db.ProductImages.Remove(image);
        await db.SaveChangesAsync();
        if (image.IsPrimary)
        {
            var next = await db.ProductImages.Where(image => image.ProductId == productId)
                .OrderBy(image => image.SortOrder).ThenBy(image => image.Id).FirstOrDefaultAsync();
            if (next is not null) { next.IsPrimary = true; await db.SaveChangesAsync(); }
        }
        await transaction.CommitAsync();
        return true;
    }

    private static ProductImageResponse Map(ProductImage image) => new()
    { Id = image.Id, ProductId = image.ProductId, ImageUrl = image.ImageUrl, IsPrimary = image.IsPrimary, SortOrder = image.SortOrder };

    public async Task<bool> ReorderAsync(int productId, IReadOnlyList<int> imageIds)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await db.Products.AnyAsync(product => product.Id == productId)) return false;
        await CommerceLocks.ProductAsync(db, productId);
        var images = await db.ProductImages.Where(image => image.ProductId == productId).ToListAsync();
        if (imageIds.Count != images.Count || imageIds.Distinct().Count() != images.Count
            || !imageIds.ToHashSet().SetEquals(images.Select(image => image.Id)))
            throw ApiException.Invalid("Provide every image ID for this product exactly once.");
        var positions = imageIds.Select((id, index) => new { id, index }).ToDictionary(x => x.id, x => x.index);
        foreach (var image in images) image.SortOrder = positions[image.Id];
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

}
