using System.ComponentModel.DataAnnotations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Coupons;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class CouponService(ApplicationDbContext db, IAuthService authService, TimeProvider timeProvider) : ICouponService
{
    public async Task<IReadOnlyList<Coupon>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await db.Coupons.AsNoTracking().OrderByDescending(coupon => coupon.CreatedAt)
            .ThenByDescending(coupon => coupon.Id).ToListAsync(cancellationToken);

    public Task<Coupon?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        db.Coupons.AsNoTracking().SingleOrDefaultAsync(coupon => coupon.Id == id, cancellationToken);

    public async Task<Coupon> CreateAsync(CouponRequest request, CancellationToken cancellationToken = default)
    {
        Validator.ValidateObject(request, new ValidationContext(request), true);
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Coupons.AnyAsync(coupon => coupon.Code == code, cancellationToken))
            throw new InvalidOperationException("Coupon code already exists.");

        var coupon = new Coupon { Code = code, CreatedAt = timeProvider.GetUtcNow().UtcDateTime };
        ApplyRequest(coupon, request);
        db.Coupons.Add(coupon);
        await SaveAsync(coupon, cancellationToken);
        return coupon;
    }

    public async Task<Coupon?> UpdateAsync(int id, CouponRequest request, CancellationToken cancellationToken = default)
    {
        Validator.ValidateObject(request, new ValidationContext(request), true);
        var coupon = await db.Coupons.FindAsync([id], cancellationToken);
        if (coupon is null) return null;

        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Coupons.AnyAsync(other => other.Code == code && other.Id != id, cancellationToken))
            throw new InvalidOperationException("Coupon code already exists.");

        ApplyRequest(coupon, request);
        coupon.Code = code;
        await SaveAsync(coupon, cancellationToken);
        return coupon;
    }

    public async Task<bool> SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken = default)
    {
        var coupon = await db.Coupons.FindAsync([id], cancellationToken);
        if (coupon is null) return false;
        coupon.IsActive = isActive;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<CouponValidationResponse> ValidateAsync(int userId, string code, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(code) || authService.GetById(userId) is null)
            return Invalid("Coupon is invalid.");

        var cart = await db.Carts.AsNoTracking().Include(cart => cart.Items)
            .SingleOrDefaultAsync(cart => cart.UserId == userId, cancellationToken);
        if (cart is null || cart.Items.Count == 0) return Invalid("Cart is empty.");

        var productIds = cart.Items.Select(item => item.ProductId).Distinct().ToArray();
        var products = await db.Products.AsNoTracking().Where(product => productIds.Contains(product.Id)).ToListAsync(cancellationToken);
        var priceTime = timeProvider.GetUtcNow().UtcDateTime;
        var prices = products.ToDictionary(product => product.Id, product => ProductPricing.UnitPrice(product, priceTime));
        if (cart.Items.Any(item => item.Quantity <= 0 || !prices.TryGetValue(item.ProductId, out var price) || price <= 0m))
            return Invalid("Cart contains an invalid product.");

        var variantIds = cart.Items.Where(i => i.ProductVariantId.HasValue).Select(i => i.ProductVariantId!.Value).ToList();
        var variants = await db.ProductVariants.AsNoTracking().Where(v => variantIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, cancellationToken);
        decimal subtotal = 0;
        foreach (var item in cart.Items)
        {
            var product = products.Single(p => p.Id == item.ProductId);
            if (product.HasVariants)
            {
                if (item.ProductVariantId is not int variantId || !variants.TryGetValue(variantId, out var variant) || !variant.IsActive || variant.ProductId != item.ProductId || variant.Price <= 0)
                    return Invalid("Choose a valid variant for each product.");
                subtotal += variant.Price * item.Quantity;
            }
            else subtotal += prices[item.ProductId] * item.Quantity;
        }
        var normalizedCode = code.Trim().ToUpperInvariant();
        var coupon = await db.Coupons.AsNoTracking()
            .SingleOrDefaultAsync(coupon => coupon.Code == normalizedCode, cancellationToken);
        if (coupon is null || !coupon.IsActive || coupon.DiscountValue <= 0m
            || (coupon.DiscountType != "Percentage" && coupon.DiscountType != "Fixed")
            || (coupon.DiscountType == "Percentage" && coupon.DiscountValue > 100m)
            || coupon.MaximumDiscountAmount < 0m || coupon.MinimumOrderAmount < 0m)
            return Invalid("Coupon is invalid.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (now < coupon.StartsAt || now >= coupon.ExpiresAt)
            return Invalid("Coupon has expired or is not active yet.");
        if (coupon.UsageLimit.HasValue && coupon.UsedCount >= coupon.UsageLimit.Value)
            return Invalid("Coupon usage limit reached.");
        if (subtotal < coupon.MinimumOrderAmount)
            return Invalid("Minimum order amount not reached.");
        if (coupon.PerCustomerLimit.HasValue)
        {
            var used = await db.CouponRedemptions.CountAsync(redemption => redemption.CouponId == coupon.Id
                && redemption.UserId == userId, cancellationToken);
            if (used >= coupon.PerCustomerLimit.Value) return Invalid("Customer usage limit reached.");
        }

        var discount = coupon.DiscountType == "Percentage"
            ? subtotal * coupon.DiscountValue / 100m : coupon.DiscountValue;
        if (coupon.MaximumDiscountAmount.HasValue) discount = Math.Min(discount, coupon.MaximumDiscountAmount.Value);
        discount = Math.Round(Math.Min(subtotal, Math.Max(0m, discount)), 2, MidpointRounding.ToEven);

        return new CouponValidationResponse
        {
            IsValid = true, Message = "Coupon applied successfully.", Code = coupon.Code,
            Subtotal = subtotal, DiscountAmount = discount, TotalAfterDiscount = subtotal - discount
        };
    }

    private async Task SaveAsync(Coupon coupon, CancellationToken cancellationToken)
    {
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.Entry(coupon).State = EntityState.Detached;
            throw new InvalidOperationException("Coupon code already exists.", exception);
        }
    }

    private static CouponValidationResponse Invalid(string message) => new() { IsValid = false, Message = message };

    private static void ApplyRequest(Coupon coupon, CouponRequest request)
    {
        coupon.DiscountType = request.DiscountType;
        coupon.DiscountValue = request.DiscountValue;
        coupon.MinimumOrderAmount = request.MinimumOrderAmount;
        coupon.MaximumDiscountAmount = request.MaximumDiscountAmount;
        coupon.UsageLimit = request.UsageLimit;
        coupon.PerCustomerLimit = request.PerCustomerLimit;
        coupon.StartsAt = AsUtc(request.StartsAt);
        coupon.ExpiresAt = AsUtc(request.ExpiresAt);
    }

    private static DateTime AsUtc(DateTime value) => value.Kind == DateTimeKind.Unspecified
        ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();
}
