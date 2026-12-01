using TheSecret.Models.Entities;

namespace TheSecret.Utility.Helpers;

internal static class ProductPricing
{
    public static bool IsDealActive(Product product, DateTime now) => product.IsActive && product.IsDealOfWeek
        && product.DealPrice is > 0m && product.DealPrice < product.Price
        && (!product.DealStartDate.HasValue || product.DealStartDate <= now)
        && (!product.DealEndDate.HasValue || product.DealEndDate > now);

    public static decimal UnitPrice(Product product, DateTime now) => IsDealActive(product, now) ? product.DealPrice!.Value : product.Price;

    public static decimal DiscountPercentage(Product product, DateTime now) => IsDealActive(product, now)
        ? decimal.Round((product.Price - product.DealPrice!.Value) / product.Price * 100m, 2) : 0m;
}
