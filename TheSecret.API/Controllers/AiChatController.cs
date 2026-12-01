using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.AiChat;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController, Route("api/ai-chat"), Authorize(Roles = "Admin", Policy = "chat.view")]
public sealed class AiChatController(ApplicationDbContext db, IAiChatService ai) : ControllerBase
{
    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new ApiException(401, "Invalid user.");

    [HttpGet("conversations")]
    public async Task<IActionResult> Conversations(CancellationToken ct) => Ok(await db.AiConversations.AsNoTracking()
        .Where(c => c.CustomerId == Owner).OrderByDescending(c => c.Id).Take(50)
        .Select(c => new { c.Id, c.CreatedAt, title = c.Messages.OrderBy(m => m.Id).Select(m => m.Content).FirstOrDefault() })
        .ToListAsync(ct));

    [HttpGet("conversations/{id:int}/messages")]
    public async Task<IActionResult> Messages(int id, CancellationToken ct)
    {
        if (!await db.AiConversations.AnyAsync(c => c.Id == id && c.CustomerId == Owner, ct)) return NotFound();
        var messages = await db.AiChatMessages.AsNoTracking().Where(m => m.ConversationId == id)
            .OrderByDescending(m => m.Id).Take(100).Select(m => new { m.Id, m.SenderType, m.Content, m.CreatedAt }).ToListAsync(ct);
        return Ok(messages.OrderBy(m => m.Id));
    }

    [HttpPost, EnableRateLimiting("ai-chat")]
    public async Task<IActionResult> Send(SendChatRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message)) throw ApiException.Invalid("Enter a message.");
        var conversation = request.ConversationId.HasValue
            ? await db.AiConversations.SingleOrDefaultAsync(c => c.Id == request.ConversationId && c.CustomerId == Owner, ct)
                ?? throw ApiException.Missing("Conversation not found.")
            : new AiConversation { CustomerId = Owner };
        var previous = conversation.Id == 0 ? [] : await db.AiChatMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversation.Id).OrderByDescending(m => m.Id).Take(20).ToListAsync(ct);
        var answer = await ai.AskAsync(request.Message, previous.OrderBy(m => m.Id)
            .Select(m => new AiChatTurn(m.SenderType == "AI" ? "model" : "user", m.Content)).ToList(), ct);
        var userMessage = new AiChatMessage { SenderType = "User", Content = request.Message.Trim() };
        var reply = new AiChatMessage { SenderType = "AI", Content = answer };
        conversation.Messages.Add(userMessage);
        conversation.Messages.Add(reply);
        if (conversation.Id == 0) db.AiConversations.Add(conversation);
        await db.SaveChangesAsync(ct);
        return Ok(new { conversationId = conversation.Id, messages = new[] { userMessage, reply }
            .Select(m => new { m.Id, m.SenderType, m.Content, m.CreatedAt }) });
    }
}
