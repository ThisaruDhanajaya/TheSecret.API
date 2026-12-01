
using TheSecret.Models.DTOs.Categories;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface ICategoryService
{
    Task<IReadOnlyList<Category>> GetAllAsync();

    Task<Category?> GetByIdAsync(int id);

    Task<Category> CreateAsync(CategoryRequest request);

    Task<Category?> UpdateAsync(
        int id,
        CategoryRequest request);

    Task<bool> DeactivateAsync(int id);
}
