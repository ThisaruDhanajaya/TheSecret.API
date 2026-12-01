using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using TheSecret.Services.Interfaces;
using TheSecret.Utility.Responses;
namespace TheSecret.API.Hubs;
[Authorize(Roles = "Admin,Customer")]
public sealed class ChatHub(IChatService service, IPermissionService permissions) : Hub
{
    private int UserId => int.TryParse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : throw new HubException("Invalid user.");
    private string Role => Context.User!.IsInRole("Admin") ? "Admin" : "Customer";
    public static string CustomerGroup(int id) => $"chat:customer:{id}";
    public static string AdminGroup(int id) => $"chat:admins:{id}";
    public override async Task OnConnectedAsync()
    {
        if (Role == "Customer") await Groups.AddToGroupAsync(Context.ConnectionId, CustomerGroup(UserId));
        await base.OnConnectedAsync();
    }
    [Authorize(Roles = "Admin", Policy = "chat.view")]
    public async Task JoinConversation(int customerId)
    {
        try { await service.HistoryAsync(customerId, UserId, Role); }
        catch (ApiException ex) { throw new HubException(ex.Message); }
        await Groups.AddToGroupAsync(Context.ConnectionId, AdminGroup(customerId));
    }
    public Task LeaveConversation(int customerId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, Role == "Admin" ? AdminGroup(customerId) : CustomerGroup(UserId));
    public async Task<TheSecret.Models.Entities.ChatMessage> SendMessage(int customerId, string message)
    {
        TheSecret.Models.Entities.ChatMessage saved;
        try { saved = await service.SendAsync(customerId, UserId, Role, message); }
        catch (ApiException ex) { throw new HubException(ex.Message); }
        await Clients.Group(CustomerGroup(customerId)).SendAsync("MessageReceived", saved);
        if (await permissions.HasPermissionAsync("Admin", "chat.view"))
            await Clients.Group(AdminGroup(customerId)).SendAsync("MessageReceived", saved);
        return saved;
    }
}
