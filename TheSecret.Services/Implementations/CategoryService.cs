
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Categories;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class CategoryService : ICategoryService
{
    private readonly ApplicationDbContext _db;

    public CategoryService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<Category>> GetAllAsync()
    {
        return await _db.Categories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Name)
            .ToListAsync();
    }

    public async Task<Category?> GetByIdAsync(int id)
    {
        return await _db.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id && c.IsActive);
    }

    public async Task<Category> CreateAsync(CategoryRequest request)
    {
        var category = new Category
        {
            Name = request.Name.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            Slug = request.Slug.Trim().ToLowerInvariant(),
            ImageUrl = request.ImageUrl,
            DisplayOrder = request.DisplayOrder,
            IsActive = true
        };

        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        return category;
    }

    public async Task<Category?> UpdateAsync(
        int id, CategoryRequest request)
    {
        var category = await _db.Categories
            .FirstOrDefaultAsync(c => c.Id == id && c.IsActive);

        if (category == null)
            return null;

        category.Name = request.Name.Trim();
        category.Description = request.Description?.Trim() ?? string.Empty;
        category.Slug = request.Slug.Trim().ToLowerInvariant();
        category.ImageUrl = request.ImageUrl;
        category.DisplayOrder = request.DisplayOrder;

        await _db.SaveChangesAsync();

        return category;
    }

    public async Task<bool> DeactivateAsync(int id)
    {
        var category = await _db.Categories.FindAsync(id);

        if (category == null || !category.IsActive)
            return false;

        category.IsActive = false;
        await _db.SaveChangesAsync();

        return true;
    }
}
