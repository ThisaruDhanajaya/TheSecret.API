using TheSecret.Models.DTOs.Products;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface IProductService
{
    IReadOnlyList<ProductResponse> GetAll(int? branchId = null, bool availableOnly = false);
    ProductResponse? GetById(int id, bool availableOnly = false);
    ProductResponse Create(ProductRequest request);
    ProductResponse? Update(int id, ProductRequest request);
    bool Delete(int id);
    Task<IReadOnlyList<ProductResponse>> GetWeeklyDealsAsync(int limit = 12);
    Task<IReadOnlyList<ProductResponse>> GetTopSellingAsync(int limit = 8, int days = 30);
    Task<IReadOnlyList<ProductResponse>> GetFeaturedAsync(int limit = 12);
    Task<ProductResponse?> UpdateFeaturedAsync(int id, UpdateFeaturedRequest request);
}
