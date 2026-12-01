using TheSecret.Models.DTOs.Branches;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface IBranchService
{
    Task<IReadOnlyList<Branch>> GetAllAsync(bool admin = false);
    Task<IReadOnlyList<Branch>> GetEligibleAsync(int userId, int? productId, bool pickup);
    Task<Branch> SaveAsync(int? id, BranchRequest request);
    Task<IReadOnlyList<BranchProductResponse>> GetProductBranchesAsync(int productId, bool admin = false);
    Task<IReadOnlyList<BranchProductResponse>> GetBranchProductsAsync(int branchId);
    Task<IReadOnlyList<BranchProductResponse>> SetProductBranchesAsync(int productId, IReadOnlyList<BranchProductRequest> requests, bool replace);
    Task<BranchProductResponse> UpdateProductBranchAsync(int productId, int branchId, UpdateBranchProductRequest request);
    Task RemoveProductBranchAsync(int productId, int branchId);
    Task<int> BackfillLegacyAsync(int branchId, LegacyBranchBackfillRequest request);
}
