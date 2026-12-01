
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class Notification
{
    public int Id { get; set; }

    public int UserId { get; set; }

    [Required, MaxLength(32)]
    public string SessionVersion { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string Title { get; set; } = "";

    [Required, MaxLength(1000)]
    public string Message { get; set; } = "";

    [Required, MaxLength(50)]
    public string Type { get; set; } = "General";

    public int? OrderId { get; set; }

    public bool IsRead { get; set; } = false;

    public DateTime CreatedAt { get; set; } =
        DateTime.UtcNow;

    public DateTime? ReadAt { get; set; }
}
