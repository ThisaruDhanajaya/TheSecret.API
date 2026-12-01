using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.AiChat;

public class SendChatRequest
{
    [Range(1, int.MaxValue)]
    public int? ConversationId { get; set; }

    [Required]
    [StringLength(4000, MinimumLength = 1)]
    public string Message { get; set; } = "";
}
