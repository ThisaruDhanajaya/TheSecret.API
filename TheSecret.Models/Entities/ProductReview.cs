
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class ProductReview
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    public int UserId { get; set; }

    public int OrderId { get; set; }

    [Required, MaxLength(32)]
    public string SessionVersion { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string ReviewerName { get; set; } = string.Empty;

    public bool IsApproved { get; set; }

    [Range(1, 5)]
    public int Rating { get; set; }

    [Required, MaxLength(1000)]
    public string Comment { get; set; } = "";

    public bool IsVerifiedPurchase { get; set; }

    public List<string> Images { get; set; } = [];

    public string Status { get; set; } = "Pending";

    public DateTime CreatedAt { get; set; } =
        DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}
