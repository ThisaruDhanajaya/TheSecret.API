
using TheSecret.Models.DTOs.Reviews;

namespace TheSecret.Services.Interfaces;

public interface IReviewService
{
    Task<IReadOnlyList<ReviewResponse>> GetAllAsync(bool? isApproved = null, int skip = 0, int take = 20, CancellationToken cancellationToken = default, string? status = null);

    Task<IReadOnlyList<ReviewResponse>>
        GetProductReviewsAsync(int productId);

    Task<double> GetAverageRatingAsync(int productId);

    Task<ReviewResponse?> CreateAsync(
        int productId,
        int userId,
        ReviewRequest request);

    Task<bool> UpdateAsync(
        int reviewId,
        int userId,
        ReviewRequest request);

    Task<bool> DeleteAsync(
        int reviewId,
        int userId);

    Task<bool> UpdateStatusAsync(
        int reviewId,
        string status);
}
