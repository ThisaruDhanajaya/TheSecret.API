using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Chat;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;
using TheSecret.Utility.Responses;
namespace TheSecret.Services.Implementations;
public sealed class ChatService(ApplicationDbContext db, IPermissionService permissions) : IChatService
{
    private async Task CheckAsync(int customerId, int userId, string role)
    {
        if (role == "Admin")
        {
            if (!await permissions.HasPermissionAsync(role, "chat.view")) throw new ApiException(403, "Chat permission is required.");
        }
        else if (role != "Customer" || customerId != userId) throw ApiException.Missing("Conversation not found.");
        if (!await db.Users.AnyAsync(u => u.Id == customerId && u.Role == "Customer" && u.IsActive)) throw ApiException.Missing("Customer not found.");
    }
    public async Task<List<ChatMessage>> HistoryAsync(int customerId, int userId, string role, int afterId = 0)
    {
        await CheckAsync(customerId, userId, role);
        return await db.ChatMessages.AsNoTracking().Where(m => m.CustomerId == customerId && m.Id > afterId).OrderBy(m => m.Id).Take(100).ToListAsync();
    }
    public async Task<ChatMessage> SendAsync(int customerId, int userId, string role, string message)
    {
        await CheckAsync(customerId, userId, role);
        if (string.IsNullOrWhiteSpace(message) || message.Length > 4000) throw ApiException.Invalid("Message must contain between 1 and 4000 characters.");
        var supportEnabled = await db.StoreSettings.AsNoTracking().OrderBy(s => s.Id)
            .Select(s => (bool?)s.IsSupportChatEnabled).FirstOrDefaultAsync() ?? true;
        if (!supportEnabled) throw new ApiException(409, "Human support is paused. Please try again later.");
        var entity = new ChatMessage { CustomerId = customerId, SenderId = userId, Message = message.Trim() };
        db.ChatMessages.Add(entity); await db.SaveChangesAsync(); return entity;
    }
    public async Task<List<ChatConversationResponse>> InboxAsync(int userId, string role)
    {
        if (role != "Admin" || !await permissions.HasPermissionAsync(role, "chat.view")) throw new ApiException(403, "Chat permission is required.");
        return await db.ChatMessages.AsNoTracking().Where(m => !db.ChatMessages.Any(later => later.CustomerId == m.CustomerId && later.Id > m.Id))
            .OrderByDescending(m => m.Id).Take(100)
            .Select(m => new ChatConversationResponse(m.CustomerId, m.Message, m.CreatedAt)).ToListAsync();
    }
}
