
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class Cart
{
    public int Id { get; set; }

    public int UserId { get; set; }

    // Legacy column retained for schema compatibility; ownership uses persistent UserId.
    [Required, MaxLength(32)]
    public string SessionVersion { get; set; } = string.Empty;

    public List<CartItem> Items { get; set; } = new();

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
