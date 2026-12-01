
using TheSecret.Models.DTOs.Orders;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface IOrderService
{
    Task<Order> CreateAsync(
        int userId,
        CreateOrderRequest request);

    Task<IReadOnlyList<Order>> GetMyOrdersAsync(
        int userId);

    Task<Order?> GetByIdAsync(
        int orderId,
        int userId);

    Task<IReadOnlyList<Order>> GetAllAsync();

    Task<bool> UpdateStatusAsync(
        int orderId,
        string status);

    Task<bool> CancelAsync(
        int orderId,
        int userId);
}
