
namespace TheSecret.Models.Entities;

public class EmailLog
{
    public int Id { get; set; }

    public string RecipientEmail { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";

    public string Status { get; set; } = "Pending";
    public string? ErrorMessage { get; set; }

    public int? OrderId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SentAt { get; set; }
}
