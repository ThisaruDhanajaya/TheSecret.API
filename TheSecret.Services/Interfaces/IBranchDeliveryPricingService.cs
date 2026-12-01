using TheSecret.Models.DTOs.Checkout;
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface IBranchDeliveryPricingService
{
    // Admin CRUD
    Task<IReadOnlyList<BranchDeliveryRuleResponse>> GetRulesAsync(int branchId);
    Task<BranchDeliveryRuleResponse?> GetRuleByIdAsync(int branchId, int ruleId);
    Task<BranchDeliveryRuleResponse> CreateRuleAsync(int branchId, BranchDeliveryRuleRequest request);
    Task<BranchDeliveryRuleResponse> UpdateRuleAsync(int branchId, int ruleId, BranchDeliveryRuleRequest request);
    Task<bool> UpdateRuleStatusAsync(int branchId, int ruleId, bool isEnabled);
    Task<bool> DeleteRuleAsync(int branchId, int ruleId);
    Task<BranchDeliveryZoneResponse> AddZoneAsync(int branchId, int ruleId, BranchDeliveryZoneRequest request);
    Task<bool> DeleteZoneAsync(int branchId, int ruleId, int zoneId);

    // Customer Fulfilment Options
    Task<FulfilmentOptionsResponse> GetFulfilmentOptionsAsync(
        int userId,
        int? productId,
        DateOnly? date,
        int? addressId,
        string? district,
        string? city,
        string? addressLine,
        decimal? latitude,
        decimal? longitude,
        int? selectedBranchId,
        int[]? cartItemIds = null,
        int quantity = 1);

    // Checkout Fee Validation & Recalculation
    Task<DateTime?> ResolveCheckoutTimeAsync(Branch? branch, IReadOnlyCollection<Product> products, string? option,
        DateTime? requestedAt, bool exactTime);
    Task<(decimal Fee, decimal? VerifiedDistanceKm, int? RuleId)> CalculateCheckoutDeliveryFeeAsync(
        Branch? branch,
        string? deliveryOption,
        DateTime? requestedAt,
        Address deliveryAddress,
        IReadOnlyCollection<Product> products);
}
