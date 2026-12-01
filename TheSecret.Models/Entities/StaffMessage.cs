using System.ComponentModel.DataAnnotations;
namespace TheSecret.Models.Entities;

public sealed class StaffMessage
{
    public int Id { get; set; }
    public int SenderId { get; set; }
    public int RecipientId { get; set; }
    [Required, MaxLength(4000)]
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
