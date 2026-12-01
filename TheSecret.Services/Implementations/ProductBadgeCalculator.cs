using TheSecret.Models.Entities;
using TheSecret.Models.DTOs.Products;

namespace TheSecret.Services.Implementations;

public static class ProductBadgeCalculator
{
    public static ProductBadgeResponse Calculate(
        Product product,
        bool isBestSeller = false)
    {
        var now = DateTime.UtcNow;

        var isOnSale =
            product.IsDealOfWeek &&
            product.DealPrice.HasValue &&
            product.DealPrice.Value > 0 &&
            product.DealPrice.Value < product.Price &&
            (!product.DealStartDate.HasValue ||
             product.DealStartDate <= now) &&
            (!product.DealEndDate.HasValue ||
             product.DealEndDate >= now);

        var discount = isOnSale && product.Price > 0
            ? (int)Math.Round(
                (product.Price - product.DealPrice!.Value)
                / product.Price * 100,
                MidpointRounding.AwayFromZero)
            : 0;

        return new ProductBadgeResponse
        {
            IsNew =
                product.CreatedAt <= now &&
                product.CreatedAt >= now.AddDays(-14),

            IsBestSeller = isBestSeller,

            IsFeatured = product.IsFeatured,

            IsSoldOut = product.StockQuantity <= 0,

            IsOnSale = isOnSale,

            DiscountPercentage = discount
        };
    }
}