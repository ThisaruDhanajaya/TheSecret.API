
using TheSecret.Models.DTOs.Addresses;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface IAddressService
{
    Task<IReadOnlyList<Address>> GetAllAsync(int userId);
    Task<Address?> GetByIdAsync(int id, int userId);
    Task<Address> CreateAsync(int userId, AddressRequest request);
    Task<bool> UpdateAsync(int id, int userId, AddressRequest request);
    Task<bool> DeleteAsync(int id, int userId);
}
