
using TheSecret.Models.DTOs;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface IBrandStoryService
{
    Task<List<BrandStory>> GetAllAsync(
        bool publicOnly, CancellationToken ct);
    Task<BrandStory?> GetByIdAsync(
        int id, bool publicOnly, CancellationToken ct);
    Task<BrandStory> CreateAsync(
        BrandStoryRequest request, CancellationToken ct);
    Task<bool> UpdateAsync(
        int id, BrandStoryRequest request, CancellationToken ct);
    Task<bool> DeleteAsync(int id, CancellationToken ct);

    Task<BrandStorySlide?> AddSlideAsync(
        int storyId, BrandStorySlideRequest request, CancellationToken ct);
    Task<bool> UpdateSlideAsync(
        int slideId, BrandStorySlideRequest request, CancellationToken ct);
    Task<bool> DeleteSlideAsync(int slideId, CancellationToken ct);
}
