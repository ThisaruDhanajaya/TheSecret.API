using System.ComponentModel.DataAnnotations;
namespace TheSecret.Models.DTOs.Chat;
public sealed class SendChatMessageRequest
{
    [Required, MaxLength(4000)] public string Message { get; set; } = "";
}
public sealed record ChatConversationResponse(int CustomerId, string LastMessage, DateTime LastMessageAt);
