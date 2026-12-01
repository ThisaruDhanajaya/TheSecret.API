
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Reviews;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class ReviewService : IReviewService
{
    private readonly ApplicationDbContext _db;
    private readonly IAuthService _auth;

    public ReviewService(ApplicationDbContext db, IAuthService auth)
    {
        _db = db;
        _auth = auth;
    }

    private static void ValidateReview(ReviewRequest request)
    {
        if (request.OrderId < 1 || request.Rating < 1 || request.Rating > 5 || string.IsNullOrWhiteSpace(request.Comment) || request.Comment.Length > 1000)
            throw ApiException.Invalid("Choose 1 to 5 stars and write a review of up to 1000 characters.");
    }
    private static ReviewResponse Map(ProductReview r) => new()
    {
        Id = r.Id,
        ProductId = r.ProductId,
        ReviewerName = r.ReviewerName,
        Status = r.Status,
        UpdatedAt = r.UpdatedAt,
        Rating = r.Rating,
        Comment = r.Comment,
        IsVerifiedPurchase = r.IsVerifiedPurchase,
        Images = r.Images,
        CreatedAt = r.CreatedAt
    };

    public async Task<IReadOnlyList<ReviewResponse>> GetAllAsync(bool? isApproved = null, int skip = 0, int take = 20, CancellationToken cancellationToken = default, string? status = null)
    {
        var reviews = _db.ProductReviews.AsNoTracking();
        if (status != null && status != "Pending" && status != "Approved" && status != "Rejected")
            throw new ArgumentException("Invalid review status.");
        if (status != null) reviews = reviews.Where(review => review.Status == status);
        if (isApproved.HasValue)
            reviews = isApproved.Value ? reviews.Where(review => review.Status == "Approved")
                : reviews.Where(review => review.Status != "Approved");
        var rows = await reviews.OrderByDescending(review => review.CreatedAt).ThenByDescending(review => review.Id)
            .Skip(skip).Take(take)
            .Select(r => new ReviewResponse
            {
                Id = r.Id, ProductId = r.ProductId,
                ProductName = _db.Products.Where(p => p.Id == r.ProductId).Select(p => p.Name).FirstOrDefault(),
                ReviewerName = r.ReviewerName, Status = r.Status, Rating = r.Rating,
                Comment = r.Comment, IsVerifiedPurchase = r.IsVerifiedPurchase, Images = r.Images,
                CreatedAt = r.CreatedAt, UpdatedAt = r.UpdatedAt
            }).ToListAsync(cancellationToken);
        return rows;
    }

    public async Task<IReadOnlyList<ReviewResponse>>
        GetProductReviewsAsync(int productId)
    {
        var reviews = await _db.ProductReviews
            .AsNoTracking()
            .Where(r => r.ProductId == productId &&
                        r.Status == "Approved")
            .OrderByDescending(r => r.CreatedAt)
            .Take(50)
            .ToListAsync();

        return reviews.Select(Map).ToList();
    }

    public async Task<double> GetAverageRatingAsync(int productId)
    {
        return await _db.ProductReviews
            .Where(r => r.ProductId == productId &&
                        r.Status == "Approved")
            .AverageAsync(r => (double?)r.Rating) ?? 0;
    }

    public async Task<ReviewResponse?> CreateAsync(
        int productId, int userId, ReviewRequest request)
    {
        ValidateReview(request);
        var customer = await _db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId && u.Role == "Customer" && u.IsActive);
        if (customer == null) return null;
        bool purchased = await _db.Orders.AnyAsync(o =>
            o.Id == request.OrderId &&
            o.UserId == userId &&
            o.Status == "Delivered" &&
            o.Items.Any(i => i.ProductId == productId));

        if (!purchased)
            return null;

        bool exists = await _db.ProductReviews.AnyAsync(r =>
            r.OrderId == request.OrderId &&
            r.ProductId == productId &&
            r.UserId == userId);

        if (exists)
            return null;

        var review = new ProductReview
        {
            ProductId = productId,
            UserId = userId,
            ReviewerName = customer.FullName,
            OrderId = request.OrderId,
            Rating = request.Rating,
            Comment = request.Comment.Trim(),
            IsVerifiedPurchase = true,
            Status = "Pending"
        };

        _db.ProductReviews.Add(review);
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException error) when (error.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        { _db.Entry(review).State = EntityState.Detached; return null; }

        return Map(review);
    }

    public async Task<bool> UpdateAsync(
        int reviewId, int userId, ReviewRequest request)
    {
        var review = await _db.ProductReviews
            .FirstOrDefaultAsync(r =>
                r.Id == reviewId &&
                r.UserId == userId);

        ValidateReview(request);
        if (review == null ||
            review.OrderId != request.OrderId)
            return false;

        if (!await _db.Users.AnyAsync(u => u.Id == userId && u.Role == "Customer" && u.IsActive)
            || !await _db.Orders.AnyAsync(o => o.Id == review.OrderId && o.UserId == userId && o.Status == "Delivered" && o.Items.Any(i => i.ProductId == review.ProductId))) return false;
        review.Rating = request.Rating;
        review.Comment = request.Comment.Trim();
        review.Status = "Pending";
        review.IsApproved = false;
        review.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int reviewId, int userId)
    {
        var review = await _db.ProductReviews
            .FirstOrDefaultAsync(r =>
                r.Id == reviewId &&
                r.UserId == userId);

        if (review == null)
            return false;

        _db.ProductReviews.Remove(review);
        await _db.SaveChangesAsync();

        return true;
    }

    public async Task<bool> UpdateStatusAsync(
        int reviewId, string status)
    {
        if (status != "Approved" && status != "Rejected")
            return false;

        var review = await _db.ProductReviews.FindAsync(reviewId);

        if (review == null)
            return false;

        review.Status = status;
        review.IsApproved = status == "Approved";
        review.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return true;
    }
}
