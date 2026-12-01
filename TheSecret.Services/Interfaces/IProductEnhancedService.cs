
using TheSecret.Models.DTOs;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface IProductEnhancedService
{
    Task<List<ProductMedia>> GetMediaAsync(
        int productId, bool publicOnly, CancellationToken ct);
    Task<ProductMedia> AddMediaAsync(
        int productId, MediaRequest request, CancellationToken ct);
    Task<bool> UpdateMediaAsync(
        int id, MediaRequest request, CancellationToken ct);
    Task<bool> DeleteMediaAsync(int id, CancellationToken ct);

    Task<List<ProductVideo>> GetVideosAsync(
        int productId, bool publicOnly, CancellationToken ct);
    Task<ProductVideo> AddVideoAsync(
        int productId, VideoRequest request, CancellationToken ct);
    Task<bool> UpdateVideoAsync(
        int id, VideoRequest request, CancellationToken ct);
    Task<bool> DeleteVideoAsync(int id, CancellationToken ct);

    Task<List<ProductContentSection>> GetSectionsAsync(
        int productId, bool publicOnly, CancellationToken ct);
    Task<ProductContentSection> AddSectionAsync(
        int productId, ContentSectionRequest request, CancellationToken ct);
    Task<bool> UpdateSectionAsync(
        int id, ContentSectionRequest request, CancellationToken ct);
    Task<bool> DeleteSectionAsync(int id, CancellationToken ct);

    Task<List<ProductSpecification>> GetSpecificationsAsync(
        int productId, CancellationToken ct);
    Task<ProductSpecification> AddSpecificationAsync(
        int productId, SpecificationRequest request, CancellationToken ct);
    Task<bool> UpdateSpecificationAsync(
        int id, SpecificationRequest request, CancellationToken ct);
    Task<bool> DeleteSpecificationAsync(int id, CancellationToken ct);
}
