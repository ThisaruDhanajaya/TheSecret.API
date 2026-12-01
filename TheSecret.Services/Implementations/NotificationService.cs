
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Notifications;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _db;
    private readonly IAuthService _auth;

    public NotificationService(ApplicationDbContext db, IAuthService auth)
    {
        _db = db;
        _auth = auth;
    }

    public async Task<IReadOnlyList<NotificationResponse>>
        GetMyNotificationsAsync(int userId)
    {
        return await _db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(50)
            .Select(n => new NotificationResponse
            {
                Id = n.Id,
                Title = n.Title,
                Message = n.Message,
                Type = n.Type,
                OrderId = n.OrderId,
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt
            })
            .ToListAsync();
    }

    public Task<int> GetUnreadCountAsync(int userId)
    {
        return _db.Notifications.CountAsync(
            n => n.UserId == userId && !n.IsRead);
    }

    public async Task<bool> MarkAsReadAsync(
        int id, int userId)
    {
        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n =>
                n.Id == id && n.UserId == userId);

        if (notification == null)
            return false;

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return true;
    }

    public async Task<int> MarkAllAsReadAsync(int userId)
    {
        var notifications = await _db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync();

        var now = DateTime.UtcNow;

        foreach (var notification in notifications)
        {
            notification.IsRead = true;
            notification.ReadAt = now;
        }

        await _db.SaveChangesAsync();
        return notifications.Count;
    }

    public async Task<bool> DeleteAsync(int id, int userId)
    {
        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n =>
                n.Id == id && n.UserId == userId);

        if (notification == null)
            return false;

        _db.Notifications.Remove(notification);
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task CreateAsync(
        int userId,
        string title,
        string message,
        string type,
        int? orderId = null)
    {
        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            Type = type,
            OrderId = orderId
        });

        await _db.SaveChangesAsync();
    }
}
