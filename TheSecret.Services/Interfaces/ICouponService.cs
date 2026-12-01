
using TheSecret.Models.DTOs.Coupons;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface ICouponService
{
    Task<IReadOnlyList<Coupon>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<Coupon?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<Coupon> CreateAsync(CouponRequest request, CancellationToken cancellationToken = default);

    Task<Coupon?> UpdateAsync(
        int id, CouponRequest request, CancellationToken cancellationToken = default);

    Task<bool> SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken = default);

    Task<CouponValidationResponse> ValidateAsync(
        int userId, string code, CancellationToken cancellationToken = default);
}
