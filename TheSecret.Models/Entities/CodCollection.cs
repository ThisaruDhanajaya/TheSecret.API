
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public sealed class CodCollection
{
    public int Id { get; set; }

    public int PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;

    public decimal CollectedAmount { get; set; }

    public int CollectedByUserId { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }

    public DateTime CollectedAt { get; set; }
        = DateTime.UtcNow;
}
