
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface IDeliveryService
{
    Task<IReadOnlyList<Delivery>> GetAllAsync();

    Task<Delivery?> GetByOrderIdAsync(
        int orderId,
        int userId);

    Task<Delivery> CreateAsync(
        CreateDeliveryRequest request);

    Task<bool> AssignAsync(
        int deliveryId,
        AssignDeliveryRequest request);

    Task<bool> UpdateStatusAsync(
        int deliveryId,
        string status);

    Task<IReadOnlyList<Delivery>> GetPendingAsync();
}
