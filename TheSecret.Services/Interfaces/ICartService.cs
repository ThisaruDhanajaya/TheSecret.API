
using TheSecret.Models.DTOs.Cart;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface ICartService
{
    Task<Cart?> GetCartAsync(int userId);

    Task<CartItem> AddItemAsync(
        int userId,
        AddCartItemRequest request);

    Task<bool> UpdateItemAsync(
        int userId,
        int itemId,
        int quantity);

    Task<bool> RemoveItemAsync(
        int userId,
        int itemId);

    Task ClearCartAsync(int userId);
}
