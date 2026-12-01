using TheSecret.Models.Entities;
using TheSecret.Models.DTOs.Chat;
namespace TheSecret.Services.Interfaces;
public interface IChatService
{
    Task<List<ChatMessage>> HistoryAsync(int customerId, int userId, string role, int afterId = 0);
    Task<ChatMessage> SendAsync(int customerId, int userId, string role, string message);
    Task<List<ChatConversationResponse>> InboxAsync(int userId, string role);
}
