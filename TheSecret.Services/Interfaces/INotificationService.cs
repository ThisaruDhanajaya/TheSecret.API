
using TheSecret.Models.DTOs.Notifications;

namespace TheSecret.Services.Interfaces;

public interface INotificationService
{
    Task<IReadOnlyList<NotificationResponse>>
        GetMyNotificationsAsync(int userId);

    Task<int> GetUnreadCountAsync(int userId);

    Task<bool> MarkAsReadAsync(int id, int userId);

    Task<int> MarkAllAsReadAsync(int userId);

    Task<bool> DeleteAsync(int id, int userId);

    Task CreateAsync(
        int userId,
        string title,
        string message,
        string type,
        int? orderId = null);
}
