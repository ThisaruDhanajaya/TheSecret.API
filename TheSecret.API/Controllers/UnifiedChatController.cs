using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

public sealed record ChatAvailability(bool AiEnabled, bool SupportEnabled);
public sealed class UnifiedMessageRequest
{
    [Range(1, int.MaxValue)] public int? ConversationId { get; set; }
    [Required, StringLength(4000, MinimumLength = 1)] public string Message { get; set; } = "";
}
public sealed class HandoffRequest { [Range(1, int.MaxValue)] public int? ConversationId { get; set; } }
public sealed record UnifiedMessage(int Id, string SenderType, string Content, DateTime CreatedAt);
public sealed record UnifiedConversation(int Id, string Mode, string Status, string? AssignedAgentId,
    List<UnifiedMessage> Messages, bool HasMore);

internal static class UnifiedChat
{
    public static async Task<ChatAvailability> Settings(ApplicationDbContext db, CancellationToken ct) =>
        await db.StoreSettings.AsNoTracking().OrderBy(s => s.Id)
            .Select(s => new ChatAvailability(s.IsAiChatEnabled, s.IsSupportChatEnabled)).FirstOrDefaultAsync(ct)
            ?? new(true, true);

    public static async Task<UnifiedConversation> View(ApplicationDbContext db, AiConversation conversation, int afterId, CancellationToken ct)
    {
        var rows = await db.AiChatMessages.AsNoTracking().Where(m => m.ConversationId == conversation.Id && m.Id > afterId)
            .OrderBy(m => m.Id).Take(101).Select(m => new UnifiedMessage(m.Id, m.SenderType, m.Content, m.CreatedAt)).ToListAsync(ct);
        return new(conversation.Id, conversation.Mode, conversation.Status, conversation.AssignedAgentId, rows.Take(100).ToList(), rows.Count > 100);
    }

    public static async Task Save(ApplicationDbContext db, AiConversation conversation, CancellationToken ct)
    {
        // Also check status on message-only writes, so a concurrent resolve/handoff cannot be overwritten.
        if (conversation.Id != 0) db.Entry(conversation).Property(c => c.Status).IsModified = true;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ApiException(409, "The conversation changed. Refresh before trying again."); }
    }
}

[ApiController, Route("api/chat-settings")]
public sealed class ChatSettingsController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await UnifiedChat.Settings(db, ct));

    [HttpPut, Authorize(Roles = "Admin", Policy = "chat.view")]
    public async Task<IActionResult> Put(ChatAvailability request, CancellationToken ct)
    {
        var settings = await db.StoreSettings.OrderBy(s => s.Id).FirstOrDefaultAsync(ct)
            ?? throw new ApiException(409, "Set up store settings before changing chat availability.");
        settings.IsAiChatEnabled = request.AiEnabled;
        settings.IsSupportChatEnabled = request.SupportEnabled;
        settings.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok(request);
    }
}

[ApiController, Route("api/customer-chat"), Authorize(Roles = "Customer")]
public sealed class CustomerChatController(ApplicationDbContext db, IAiChatService ai) : ControllerBase
{
    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new ApiException(401, "Sign in to chat.");

    private async Task<AiConversation> Own(int id, CancellationToken ct) =>
        await db.AiConversations.SingleOrDefaultAsync(c => c.Id == id && c.CustomerId == Owner, ct)
            ?? throw ApiException.Missing("Conversation not found.");

    [HttpGet("current")]
    public async Task<IActionResult> Current(CancellationToken ct)
    {
        var row = await db.AiConversations.AsNoTracking().Where(c => c.CustomerId == Owner).OrderByDescending(c => c.Id).FirstOrDefaultAsync(ct);
        return row == null ? NoContent() : Ok(await UnifiedChat.View(db, row, 0, ct));
    }

    [HttpGet("conversations/{id:int}")]
    public async Task<IActionResult> History(int id, [FromQuery, Range(0, int.MaxValue)] int afterId, CancellationToken ct) =>
        Ok(await UnifiedChat.View(db, await Own(id, ct), afterId, ct));

    [HttpPost("messages"), EnableRateLimiting("ai-chat")]
    public async Task<IActionResult> Send(UnifiedMessageRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > 4000) throw ApiException.Invalid("Enter a message of up to 4000 characters.");
        var settings = await UnifiedChat.Settings(db, ct);
        var conversation = request.ConversationId.HasValue ? await Own(request.ConversationId.Value, ct) : new AiConversation { CustomerId = Owner };
        if (conversation.Status == "Resolved") throw new ApiException(409, "This conversation is resolved. Start a new chat.");
        if (conversation.Id == 0 && !settings.AiEnabled && settings.SupportEnabled) { conversation.Mode = "Human"; conversation.Status = "Waiting"; }
        var human = conversation.Mode == "Human";
        if (human ? !settings.SupportEnabled : !settings.AiEnabled)
            throw new ApiException(409, human ? "Human support is paused." : "AI chat is paused. You can request human support.");
        var saved = new AiChatMessage { SenderType = "User", Content = request.Message.Trim() };
        var messages = new List<AiChatMessage> { saved };
        if (!human)
        {
            var history = conversation.Id == 0 ? [] : await db.AiChatMessages.AsNoTracking()
                .Where(m => m.ConversationId == conversation.Id && (m.SenderType == "User" || m.SenderType == "AI"))
                .OrderByDescending(m => m.Id).Take(20).ToListAsync(ct);
            var answer = await ai.AskAsync(request.Message, history.OrderBy(m => m.Id)
                .Select(m => new AiChatTurn(m.SenderType == "AI" ? "model" : "user", m.Content)).ToList(), ct);
            if (conversation.Id != 0)
            {
                await db.Entry(conversation).ReloadAsync(ct);
                if (conversation.Mode != "AI" || conversation.Status != "AIActive") throw new ApiException(409, "The conversation changed. Refresh before sending again.");
            }
            if (!(await UnifiedChat.Settings(db, ct)).AiEnabled) throw new ApiException(409, "AI chat is paused.");
            messages.Add(new AiChatMessage { SenderType = "AI", Content = answer });
        }
        foreach (var message in messages) conversation.Messages.Add(message);
        if (conversation.Id == 0) db.AiConversations.Add(conversation);
        await UnifiedChat.Save(db, conversation, ct);
        return Ok(new UnifiedConversation(conversation.Id, conversation.Mode, conversation.Status, conversation.AssignedAgentId,
            messages.Select(m => new UnifiedMessage(m.Id, m.SenderType, m.Content, m.CreatedAt)).ToList(), false));
    }

    [HttpPost("handoff"), EnableRateLimiting("ai-chat")]
    public async Task<IActionResult> Handoff(HandoffRequest request, CancellationToken ct)
    {
        if (!(await UnifiedChat.Settings(db, ct)).SupportEnabled) throw new ApiException(409, "Human support is paused. Please try again later.");
        var row = request.ConversationId.HasValue ? await Own(request.ConversationId.Value, ct) : new AiConversation { CustomerId = Owner };
        if (row.Status == "Resolved") throw new ApiException(409, "Start a new chat to contact support again.");
        if (row.Mode != "Human") { row.Mode = "Human"; row.Status = "Waiting"; }
        if (row.Id == 0) db.AiConversations.Add(row);
        await UnifiedChat.Save(db, row, ct);
        return Ok(await UnifiedChat.View(db, row, 0, ct));
    }
}

[ApiController, Route("api/support-conversations"), Authorize(Roles = "Admin", Policy = "chat.view")]
public sealed class SupportConversationsController(ApplicationDbContext db) : ControllerBase
{
    private async Task<AiConversation> Find(int id, CancellationToken ct) =>
        await db.AiConversations.SingleOrDefaultAsync(c => c.Id == id && c.Mode == "Human", ct)
            ?? throw ApiException.Missing("Support conversation not found.");

    [HttpGet]
    public async Task<IActionResult> Inbox(CancellationToken ct) => Ok(await (
        from c in db.AiConversations.AsNoTracking()
        join u in db.Users.AsNoTracking() on c.CustomerId equals u.Id.ToString()
        where c.Mode == "Human" && u.Role == "Customer"
        orderby c.Status == "Waiting" descending, c.Id descending
        select new { c.Id, c.Status, c.AssignedAgentId, c.CreatedAt, customerId = u.Id, u.FullName, u.Email, u.PhoneNumber,
            lastMessage = c.Messages.OrderByDescending(m => m.Id).Select(m => m.Content).FirstOrDefault() }
        ).Take(100).ToListAsync(ct));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> History(int id, [FromQuery, Range(0, int.MaxValue)] int afterId, CancellationToken ct) =>
        Ok(await UnifiedChat.View(db, await Find(id, ct), afterId, ct));

    [HttpPost("{id:int}/reply")]
    public async Task<IActionResult> Reply(int id, UnifiedMessageRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > 4000) throw ApiException.Invalid("Enter a message of up to 4000 characters.");
        if (!(await UnifiedChat.Settings(db, ct)).SupportEnabled) throw new ApiException(409, "Human support is paused. Enable it before replying.");
        var row = await Find(id, ct);
        if (row.Status == "Resolved") throw new ApiException(409, "This conversation is resolved.");
        row.Status = "Active";
        row.AssignedAgentId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var message = new AiChatMessage { SenderType = "Support", Content = request.Message.Trim() };
        row.Messages.Add(message);
        await UnifiedChat.Save(db, row, ct);
        return Ok(new UnifiedConversation(row.Id, row.Mode, row.Status, row.AssignedAgentId,
            [new(message.Id, message.SenderType, message.Content, message.CreatedAt)], false));
    }

    [HttpPost("{id:int}/resolve")]
    public async Task<IActionResult> Resolve(int id, CancellationToken ct)
    {
        var row = await Find(id, ct);
        row.Status = "Resolved";
        await UnifiedChat.Save(db, row, ct);
        return NoContent();
    }
}
