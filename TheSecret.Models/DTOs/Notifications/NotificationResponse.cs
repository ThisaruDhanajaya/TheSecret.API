
namespace TheSecret.Models.DTOs.Notifications;

public sealed class NotificationResponse
{
    public int Id { get; init; }
    public string Title { get; init; } = "";
    public string Message { get; init; } = "";
    public string Type { get; init; } = "";
    public int? OrderId { get; init; }
    public bool IsRead { get; init; }
    public DateTime CreatedAt { get; init; }
}
