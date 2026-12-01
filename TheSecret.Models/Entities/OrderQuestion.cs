
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class OrderQuestion
{
    public int Id { get; set; }

    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public int? OrderItemId { get; set; }
    public OrderItem? OrderItem { get; set; }

    public int CustomerId { get; set; }

    [Required, MaxLength(2000)]
    public string Question { get; set; } = "";

    // Open, PendingVendor, Answered, Closed
    [MaxLength(30)]
    public string Status { get; set; } = "Open";

    // Null means Admin / own branch support
    public int? AssignedVendorId { get; set; }
    public Vendor? AssignedVendor { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<OrderQuestionReply> Replies { get; set; } = new();
}
