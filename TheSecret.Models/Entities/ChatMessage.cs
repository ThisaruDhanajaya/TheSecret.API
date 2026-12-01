using System.ComponentModel.DataAnnotations;
namespace TheSecret.Models.Entities;
public sealed class ChatMessage
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int SenderId { get; set; }
    [MaxLength(4000)] public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
