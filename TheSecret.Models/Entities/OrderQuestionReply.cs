
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class OrderQuestionReply
{
    public int Id { get; set; }

    public int OrderQuestionId { get; set; }
    public OrderQuestion OrderQuestion { get; set; } = null!;

    public int SenderId { get; set; }

    // Customer, Admin, Vendor
    [Required, MaxLength(20)]
    public string SenderRole { get; set; } = "";

    // Vendor replies are internal until Admin responds.
    public bool IsInternal { get; set; }

    [Required, MaxLength(4000)]
    public string Message { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
