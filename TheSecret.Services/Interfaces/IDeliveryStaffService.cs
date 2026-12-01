using TheSecret.Models.DTOs.DeliveryStaff;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface IDeliveryStaffService
{
    Task<IReadOnlyList<DeliveryStaffResponse>> ListAsync();
    Task<DeliveryStaff> GetAsync(int id);
    Task<DeliveryStaffResponse> SaveAsync(int? id, SaveDeliveryStaffRequest request);
    Task DeleteAsync(int id);
    Task<string?> SetPhotoAsync(int id, string path);
}
