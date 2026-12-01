using TheSecret.Models.DTOs.Wishlist;

namespace TheSecret.Services.Interfaces;

public interface IWishlistService
{
    Task<List<WishlistResponse>> GetAllAsync(int userId);

    Task<WishlistResponse?> AddAsync(
        int userId, int productId);

    Task<bool> RemoveAsync(
        int userId, int productId);

    Task<bool> ExistsAsync(
        int userId, int productId);
}