using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.Configuration;
using TheSecret.Models.DTOs.AiChat;
using TheSecret.Models.DTOs.DeliveryStaff;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using TheSecret.Services.Interfaces;
using TheSecret.Utility.Responses;
using Xunit;

namespace TheSecret.Tests;

public sealed class AiChatDeliveryStaffTests
{
    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static AiChatController Controller(ApplicationDbContext db, IAiChatService ai, string owner = "1") => new(db, ai)
    {
        ControllerContext = new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, owner)], "test")) } }
    };

    [Fact]
    public async Task GeminiUsesHeaderAndConversationRolesAndParsesTextParts()
    {
        var handler = new Handler(async request =>
        {
            Assert.Equal("secret-test", request.Headers.GetValues("x-goog-api-key").Single());
            Assert.DoesNotContain("secret-test", request.RequestUri!.ToString());
            Assert.EndsWith("gemini-flash-latest:generateContent", request.RequestUri.ToString());
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var contents = body.RootElement.GetProperty("contents");
            Assert.Equal(new[] { "user", "model", "user" }, contents.EnumerateArray().Select(c => c.GetProperty("role").GetString()));
            Assert.Equal("Follow up", contents[2].GetProperty("parts")[0].GetProperty("text").GetString());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""
                {"candidates":[{"content":{"parts":[{"text":"Internal","thought":true},{"text":"Hello"},{"text":"there"}]}}]}
                """) };
        });
        var ai = new GeminiChatService(new HttpClient(handler), Options.Create(new AiSettings { ApiKey = "secret-test" }));
        Assert.Equal("Hello\nthere", await ai.AskAsync("Follow up", [new("user", "Hi"), new("model", "Hello")]));
    }

    [Theory]
    [InlineData(429, 429)] [InlineData(403, 502)] [InlineData(500, 502)]
    public async Task GeminiDoesNotExposeProviderErrors(int providerStatus, int expected)
    {
        var ai = new GeminiChatService(new HttpClient(new Handler(_ => Task.FromResult(new HttpResponseMessage((HttpStatusCode)providerStatus)
            { Content = new StringContent("sensitive-provider-details") }))), Options.Create(new AiSettings { ApiKey = "test" }));
        var error = await Assert.ThrowsAsync<ApiException>(() => ai.AskAsync("Hello"));
        Assert.Equal(expected, error.StatusCode);
        Assert.DoesNotContain("sensitive-provider-details", error.Message);
    }

    [Theory]
    [InlineData("{\"candidates\":[]}")]
    [InlineData("{\"promptFeedback\":{\"blockReason\":\"SAFETY\"}}")]
    [InlineData("invalid JSON")]
    public async Task GeminiHandlesBlockedEmptyAndMalformedResponses(string body)
    {
        var ai = new GeminiChatService(new HttpClient(new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent(body) }))), Options.Create(new AiSettings { ApiKey = "test" }));
        Assert.Equal(502, (await Assert.ThrowsAsync<ApiException>(() => ai.AskAsync("Hello"))).StatusCode);
    }

    [Fact]
    public async Task UnconfiguredAiReturnsServiceUnavailableWithoutHttpRequest()
    {
        var ai = new GeminiChatService(new HttpClient(new Handler(_ => throw new Exception("Must not send"))), Options.Create(new AiSettings()));
        Assert.Equal(503, (await Assert.ThrowsAsync<ApiException>(() => ai.AskAsync("Hello"))).StatusCode);
    }

    [Fact]
    public async Task ChatPersistsBothTurnsAndUsesSavedHistoryForFollowUp()
    {
        using var db = Database();
        var ai = new FakeAi();
        var controller = Controller(db, ai);
        await controller.Send(new SendChatRequest { Message = "Hello" }, default);
        var conversation = await db.AiConversations.SingleAsync();
        Assert.Equal("1", conversation.CustomerId);
        Assert.Equal(2, await db.AiChatMessages.CountAsync());
        await controller.Send(new SendChatRequest { ConversationId = conversation.Id, Message = "Follow up" }, default);
        Assert.Equal(new[] { "user", "model" }, ai.History!.Select(t => t.Role));
        Assert.Equal(4, await db.AiChatMessages.CountAsync());
    }

    [Fact]
    public async Task ChatCannotReadOrAppendAnotherUsersConversation()
    {
        using var db = Database(); var ai = new FakeAi();
        db.AiConversations.Add(new AiConversation { CustomerId = "2" }); await db.SaveChangesAsync();
        var id = (await db.AiConversations.SingleAsync()).Id;
        var controller = Controller(db, ai);
        Assert.IsType<NotFoundResult>(await controller.Messages(id, default));
        Assert.Equal(404, (await Assert.ThrowsAsync<ApiException>(() => controller.Send(new() { ConversationId = id, Message = "No" }, default))).StatusCode);
        Assert.Equal(0, ai.Calls);
    }

    [Fact]
    public async Task ProviderFailureDoesNotPersistPartialConversation()
    {
        using var db = Database(); var ai = new FakeAi { Fail = true };
        await Assert.ThrowsAsync<ApiException>(() => Controller(db, ai).Send(new() { Message = "Hello" }, default));
        Assert.Empty(db.AiConversations); Assert.Empty(db.AiChatMessages);
    }

    [Fact]
    public async Task StaffCanBeUpdatedAndRemovedWithoutLosingHistory()
    {
        using var db = Database(); var service = new DeliveryStaffService(db);
        var created = await service.SaveAsync(null, new() { FullName = " Rider ", Phone = "0771234567" });
        Assert.Equal("Rider", created.FullName);
        await service.SaveAsync(created.Id, new() { FullName = "Updated", Phone = "0771234567", IsActive = false });
        Assert.False((await service.ListAsync()).Single().IsActive);
        await service.DeleteAsync(created.Id);
        Assert.Empty(await service.ListAsync());
        Assert.True((await db.DeliveryStaff.SingleAsync()).IsDeleted);
        Assert.Equal(404, (await Assert.ThrowsAsync<ApiException>(() => service.GetAsync(created.Id))).StatusCode);
    }

    [Fact]
    public async Task StaffWithUnfinishedDeliveriesCannotBeRemoved()
    {
        using var db = Database(); var service = new DeliveryStaffService(db);
        var staff = await service.SaveAsync(null, new() { FullName = "Rider", Phone = "0771234567" });
        db.Deliveries.Add(new Delivery { OrderId = 1, DeliveryStaffId = staff.Id, Status = "Assigned" }); await db.SaveChangesAsync();
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => service.DeleteAsync(staff.Id))).StatusCode);
        Assert.Single(await service.ListAsync());
    }

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> callback) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => callback(request);
    }
    private sealed class FakeAi : IAiChatService
    {
        public int Calls; public bool Fail; public IReadOnlyList<AiChatTurn>? History;
        public Task<string> AskAsync(string message, IReadOnlyList<AiChatTurn>? history = null, CancellationToken cancellationToken = default)
        {
            Calls++; History = history;
            if (Fail) throw new ApiException(502, "Provider unavailable");
            return Task.FromResult("Assistant reply");
        }
    }
}
