using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface IDeliveryOptionsService
{
    Task<DeliveryOptionsResponse> GetOptionsAsync(int userId, int? productId, DateOnly? date, int? branchId = null);
    Task<DeliveryOptionsResponse> GetProductOptionsAsync(IReadOnlyCollection<Product> products, DateOnly? date, int minimumPreparationHours = 0,
        DeliveryPolicy? branchPolicy = null, DateOnly? notBeforeDate = null);
    Task<DateTime?> ValidateAsync(IReadOnlyCollection<Product> products, string? option, DateTime? requestedAt, int minimumPreparationHours = 0);
    Task<DeliveryPolicyResponse> GetPolicyAsync(string scope, int id);
    Task<DeliveryPolicyResponse> SavePolicyAsync(string scope, int id, DeliveryPolicyRequest request);
    Task DeletePolicyAsync(string scope, int id);
}
