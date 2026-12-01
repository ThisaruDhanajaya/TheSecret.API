using TheSecret.Models.DTOs.Vendors;

namespace TheSecret.Services.Interfaces;

public interface IVendorService
{
    Task<List<VendorResponse>> GetAllAsync();
    Task<VendorResponse?> GetByIdAsync(int id);
    Task<VendorResponse> CreateAsync(CreateVendorRequest request);
    Task<bool> UpdateAsync(int id, UpdateVendorRequest request);
    Task<bool> DeactivateAsync(int id);
    Task<object> GetAssignmentsAsync(int id);
    Task AssignProductAsync(int id, AssignVendorProductRequest request);
    Task RemoveProductAsync(int id, int productId);
    Task AssignBranchAsync(int id, int branchId);
    Task RemoveBranchAsync(int id, int branchId);
    Task SetUserAccessAsync(int id, int userId, bool active);
}