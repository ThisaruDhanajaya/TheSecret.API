using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.Models.DTOs.Classifications;

namespace TheSecret.Services.Implementations;

public sealed class ClassificationService(ApplicationDbContext db)
{
    public Task<List<SubCategory>> Subcategories(bool all = false, int? categoryId = null) =>
        db.SubCategories.AsNoTracking().Where(s => (!categoryId.HasValue || s.CategoryId == categoryId)
            && (all || s.IsActive && db.Categories.Any(c => c.Id == s.CategoryId && c.IsActive)))
            .OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name).ToListAsync();

    public Task<List<ProductType>> Types(bool all = false, int? subCategoryId = null) =>
        db.ProductTypes.AsNoTracking().Where(t => (!subCategoryId.HasValue || t.SubCategoryId == subCategoryId)
            && (all || t.IsActive && db.SubCategories.Any(s => s.Id == t.SubCategoryId && s.IsActive
                && db.Categories.Any(c => c.Id == s.CategoryId && c.IsActive))))
            .OrderBy(t => t.DisplayOrder).ThenBy(t => t.Name).ToListAsync();

    public async Task<SubCategory?> SaveSubcategory(int? id, SubCategoryRequest request)
    {
        Validate(request);
        var record = id.HasValue ? await db.SubCategories.FindAsync(id.Value) : new SubCategory();
        if (record is null) return null;
        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId && c.IsActive))
            throw ApiException.Invalid("Choose an existing active parent category.");
        if (id.HasValue && record.CategoryId != request.CategoryId && await db.Products.AnyAsync(p => p.SubCategoryId == id))
            throw ApiException.Conflict("This subcategory is used by products. Create a new subcategory to change its parent.");
        if (await db.SubCategories.AnyAsync(s => s.CategoryId == request.CategoryId && s.Slug == request.Slug && s.Id != (id ?? 0)))
            throw ApiException.Conflict("This URL slug is already used in the selected category.");
        record.CategoryId = request.CategoryId; record.Name = request.Name.Trim(); record.Slug = request.Slug.Trim();
        record.Description = request.Description?.Trim(); record.DisplayOrder = request.DisplayOrder; record.IsActive = request.IsActive;
        if (!id.HasValue) db.SubCategories.Add(record);
        await db.SaveChangesAsync(); return record;
    }

    public async Task<ProductType?> SaveType(int? id, ProductTypeRequest request)
    {
        Validate(request);
        var record = id.HasValue ? await db.ProductTypes.FindAsync(id.Value) : new ProductType();
        if (record is null) return null;
        if (!await db.SubCategories.AnyAsync(s => s.Id == request.SubCategoryId && s.IsActive
                && db.Categories.Any(c => c.Id == s.CategoryId && c.IsActive)))
            throw ApiException.Invalid("Choose an existing active subcategory.");
        if (id.HasValue && record.SubCategoryId != request.SubCategoryId && await db.Products.AnyAsync(p => p.ProductTypeId == id))
            throw ApiException.Conflict("This type is used by products. Create a new type to change its parent.");
        if (await db.ProductTypes.AnyAsync(t => t.SubCategoryId == request.SubCategoryId && t.Slug == request.Slug && t.Id != (id ?? 0)))
            throw ApiException.Conflict("This URL slug is already used in the selected subcategory.");
        record.SubCategoryId = request.SubCategoryId; record.Name = request.Name.Trim(); record.Slug = request.Slug.Trim();
        record.Description = request.Description?.Trim(); record.DisplayOrder = request.DisplayOrder; record.IsActive = request.IsActive;
        if (!id.HasValue) db.ProductTypes.Add(record);
        await db.SaveChangesAsync(); return record;
    }

    public async Task<bool> DeactivateSubcategory(int id)
    {
        var item = await db.SubCategories.FindAsync(id);
        if (item is null) return false;
        item.IsActive = false; await db.SaveChangesAsync(); return true;
    }
    public async Task<bool> DeactivateType(int id)
    {
        var item = await db.ProductTypes.FindAsync(id);
        if (item is null) return false;
        item.IsActive = false; await db.SaveChangesAsync(); return true;
    }
    private static void Validate(object request)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, true))
            throw ApiException.Invalid(string.Join(" ", errors.Select(e => e.ErrorMessage)));
    }
}
