namespace TheSecret.Models.Entities;

public class AiChatMessage
{
    public int Id { get; set; }

    public int ConversationId { get; set; }

    public AiConversation Conversation { get; set; }
        = null!;

    public string SenderType { get; set; } = "";

    public string Content { get; set; } = "";

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;
}