using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using TheSecret.API.Hubs;
using TheSecret.Models.DTOs.Chat;
using TheSecret.Services.Interfaces;
namespace TheSecret.API.Controllers;
[ApiController, Route("api/chat"), Authorize(Roles = "Admin,Customer")]
public sealed class ChatController(IChatService service, IHubContext<ChatHub> hub, IPermissionService permissions) : ControllerBase
{
    private int UserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : throw new ApiException(401, "Invalid user.");
    private string Role => User.IsInRole("Admin") ? "Admin" : "Customer";
    [HttpGet("conversations"), Authorize(Roles = "Admin", Policy = "chat.view")]
    public async Task<IActionResult> Inbox() => Ok(await service.InboxAsync(UserId, Role));
    [HttpGet("conversations/{customerId:int}/messages")]
    public async Task<IActionResult> History(int customerId, [FromQuery] int afterId = 0) => Ok(await service.HistoryAsync(customerId, UserId, Role, afterId));
    [HttpPost("conversations/{customerId:int}/messages")]
    public async Task<IActionResult> Send(int customerId, SendChatMessageRequest request)
    {
        var saved = await service.SendAsync(customerId, UserId, Role, request.Message);
        await hub.Clients.Group(ChatHub.CustomerGroup(customerId)).SendAsync("MessageReceived", saved);
        if (await permissions.HasPermissionAsync("Admin", "chat.view"))
            await hub.Clients.Group(ChatHub.AdminGroup(customerId)).SendAsync("MessageReceived", saved);
        return Ok(saved);
    }
}
