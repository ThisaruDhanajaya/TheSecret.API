
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TheSecret.Models.Entities;

public class Payment
{
    public int Id { get; set; }

    public int OrderId { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public Order Order { get; set; } = null!;

    [Required, MaxLength(30)]
    public string Method { get; set; } = "";

    [Required, MaxLength(30)]
    public string Status { get; set; } = "Pending";

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    [MaxLength(3)]
    public string Currency { get; set; } = "LKR";

    [MaxLength(150)]
    public string? TransactionReference { get; set; }

    [MaxLength(50)]
    public string? Provider { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? PaidAt { get; set; }
    [MaxLength(150)] public string? BillingName { get; set; }
    [MaxLength(255)] public string? BillingEmail { get; set; }
}
