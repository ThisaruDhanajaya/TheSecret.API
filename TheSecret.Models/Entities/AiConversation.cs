namespace TheSecret.Models.Entities;

public class AiConversation
{
    public int Id { get; set; }

    public string CustomerId { get; set; } = "";

    public string Mode { get; set; } = "AI";

    public string Status { get; set; } = "AIActive";

    public string? AssignedAgentId { get; set; }

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public ICollection<AiChatMessage> Messages
        { get; set; } = new List<AiChatMessage>();
}