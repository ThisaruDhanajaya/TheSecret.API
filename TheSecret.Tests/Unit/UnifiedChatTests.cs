using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;
using TheSecret.Utility.Responses;
using Xunit;

namespace TheSecret.Tests;

public sealed class UnifiedChatTests
{
    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static T AsUser<T>(T controller, string id, string role) where T : ControllerBase
    {
        controller.ControllerContext = new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, role)], "test")) } };
        return controller;
    }
    private sealed class FakeAi : IAiChatService
    {
        public int Calls;
        public bool Fail;
        public Task<string> AskAsync(string message, IReadOnlyList<AiChatTurn>? history = null, CancellationToken cancellationToken = default)
        { Calls++; if (Fail) throw new ApiException(503, "Unavailable"); return Task.FromResult("Your exact fee is confirmed at checkout."); }
    }
    private static UnifiedConversation Value(IActionResult result) => Assert.IsType<UnifiedConversation>(Assert.IsType<OkObjectResult>(result).Value);

    [Fact]
    public async Task FullHandoffKeepsAiHistoryAndRepliesInOneConversation()
    {
        using var db = Database(); var ai = new FakeAi();
        db.Users.Add(new User { Id = 42, FullName = "Customer", Email = "customer@example.test" });
        await db.SaveChangesAsync();
        var customer = AsUser(new CustomerChatController(db, ai), "42", "Customer");
        var created = Value(await customer.Send(new() { Message = "Delivery charges?" }, default));
        Assert.Equal("AIActive", created.Status); Assert.Equal(2, created.Messages.Count);
        var transferred = Value(await customer.Handoff(new() { ConversationId = created.Id }, default));
        Assert.Equal(created.Id, transferred.Id); Assert.Equal("Waiting", transferred.Status);
        Assert.Equal(new[] { "User", "AI" }, transferred.Messages.Select(m => m.SenderType));
        await customer.Handoff(new() { ConversationId = created.Id }, default);
        Assert.Single(db.AiConversations);
        var admin = AsUser(new SupportConversationsController(db), "1", "Admin");
        Assert.IsType<OkObjectResult>(await admin.Inbox(default));
        var reply = Value(await admin.Reply(created.Id, new() { Message = "Hello, how can I help?" }, default));
        Assert.Equal("Active", reply.Status); Assert.Equal("1", reply.AssignedAgentId);
        var refreshed = Value(await customer.History(created.Id, created.Messages.Last().Id, default));
        Assert.Single(refreshed.Messages); Assert.Equal("Support", refreshed.Messages[0].SenderType);
        await admin.Resolve(created.Id, default);
        Assert.Equal("Resolved", Value(await customer.History(created.Id, 0, default)).Status);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => customer.Send(new() { ConversationId = created.Id, Message = "More" }, default))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => admin.Reply(created.Id, new() { Message = "More" }, default))).StatusCode);
        Assert.Equal(1, ai.Calls);
    }

    [Fact]
    public async Task CustomerCannotReadSendOrTransferAnotherCustomersConversation()
    {
        using var db = Database(); var ai = new FakeAi();
        db.AiConversations.Add(new AiConversation { Id = 9, CustomerId = "43" }); await db.SaveChangesAsync();
        var customer = AsUser(new CustomerChatController(db, ai), "42", "Customer");
        Assert.IsType<NoContentResult>(await customer.Current(default));
        Assert.Equal(404, (await Assert.ThrowsAsync<ApiException>(() => customer.History(9, 0, default))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<ApiException>(() => customer.Send(new() { ConversationId = 9, Message = "Read this" }, default))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<ApiException>(() => customer.Handoff(new() { ConversationId = 9 }, default))).StatusCode);
        Assert.Equal(0, ai.Calls); Assert.Empty(db.AiChatMessages);
    }

    [Fact]
    public async Task AvailabilityIsPersistedAndEnforcedOnAllNewMessages()
    {
        using var db = Database(); var ai = new FakeAi();
        db.StoreSettings.Add(new StoreSetting()); await db.SaveChangesAsync();
        var settings = new ChatSettingsController(db);
        await settings.Put(new(false, true), default);
        Assert.False((await db.StoreSettings.SingleAsync()).IsAiChatEnabled);
        var customer = AsUser(new CustomerChatController(db, ai), "42", "Customer");
        var human = Value(await customer.Send(new() { Message = "Please help" }, default));
        Assert.Equal("Human", human.Mode); Assert.Equal("Waiting", human.Status); Assert.Equal(0, ai.Calls);
        await settings.Put(new(false, false), default);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => customer.Send(new() { ConversationId = human.Id, Message = "More" }, default))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => customer.Handoff(new(), default))).StatusCode);
        var admin = AsUser(new SupportConversationsController(db), "1", "Admin");
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => admin.Reply(human.Id, new() { Message = "Hello" }, default))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => customer.Send(new() { Message = "New" }, default))).StatusCode);
        Assert.Single(db.AiChatMessages);
        await settings.Put(new(true, true), default);
        Assert.Equal("Active", Value(await admin.Reply(human.Id, new() { Message = "We are back" }, default)).Status);
    }

    [Fact]
    public async Task ProviderFailureDoesNotSavePartialConversation()
    {
        using var db = Database();
        var customer = AsUser(new CustomerChatController(db, new FakeAi { Fail = true }), "42", "Customer");
        await Assert.ThrowsAsync<ApiException>(() => customer.Send(new() { Message = "Hello" }, default));
        Assert.Empty(db.AiConversations); Assert.Empty(db.AiChatMessages);
    }

    [Fact]
    public async Task PausingSupportAlsoBlocksLegacyCustomerAndAdminMessagesButKeepsHistory()
    {
        using var db = Database();
        db.Users.Add(new User { Id = 42, FullName = "Customer", Email = "customer@example.test" });
        db.RolePermissions.Add(new RolePermission { RoleName = "Admin", PermissionKey = "chat.view" });
        db.StoreSettings.Add(new StoreSetting { IsSupportChatEnabled = false });
        db.ChatMessages.Add(new ChatMessage { CustomerId = 42, SenderId = 42, Message = "Earlier message" });
        await db.SaveChangesAsync();
        var service = new TheSecret.Services.Implementations.ChatService(db, new TheSecret.Services.Implementations.PermissionService(db));
        Assert.Single(await service.HistoryAsync(42, 42, "Customer"));
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => service.SendAsync(42, 42, "Customer", "Blocked"))).StatusCode);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => service.SendAsync(42, 1, "Admin", "Blocked"))).StatusCode);
        Assert.Single(db.ChatMessages);
    }

    [Fact]
    public async Task PaginationReturnsEveryMessageWithoutCrossingConversationBoundaries()
    {
        using var db = Database();
        var row = new AiConversation { CustomerId = "42" };
        for (var i = 0; i < 125; i++) row.Messages.Add(new AiChatMessage { SenderType = "User", Content = "Message " + i });
        db.AiConversations.Add(row); await db.SaveChangesAsync();
        var customer = AsUser(new CustomerChatController(db, new FakeAi()), "42", "Customer");
        var first = Value(await customer.History(row.Id, 0, default));
        Assert.True(first.HasMore); Assert.Equal(100, first.Messages.Count);
        var next = Value(await customer.History(row.Id, first.Messages.Last().Id, default));
        Assert.False(next.HasMore); Assert.Equal(25, next.Messages.Count);
        Assert.Empty(first.Messages.Select(m => m.Id).Intersect(next.Messages.Select(m => m.Id)));
    }
}
