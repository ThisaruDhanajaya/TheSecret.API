
using Microsoft.AspNetCore.Http;
using TheSecret.Models.DTOs.Products;

namespace TheSecret.Services.Interfaces;

public interface IProductImageService
{
    Task<bool> ReorderAsync(int productId, IReadOnlyList<int> imageIds);
    Task<ProductImageContent?> GetContentAsync(int productId, int imageId);

    Task<IReadOnlyList<ProductImageResponse>> GetAllAsync(
        int productId);

    Task<ProductImageResponse?> UploadAsync(
        int productId,
        IFormFile file);

    Task<bool> SetPrimaryAsync(
        int productId,
        int imageId);

    Task<bool> DeleteAsync(
        int productId,
        int imageId);
}
