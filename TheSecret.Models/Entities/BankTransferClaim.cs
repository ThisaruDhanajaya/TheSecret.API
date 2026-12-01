
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public sealed class BankTransferClaim
{
    public int Id { get; set; }

    public int PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;

    [Required, MaxLength(150)]
    public string CustomerReference { get; set; } = "";

    [Required, MaxLength(30)]
    public string Status { get; set; } = "Submitted";

    [MaxLength(150)]
    public string? VerifiedTransactionId { get; set; }

    [MaxLength(1000)]
    public string? AdminNote { get; set; }

    public int? ReviewedByUserId { get; set; }

    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }

    [MaxLength(150)] public string? SenderName { get; set; }
    public DateTime? TransferDate { get; set; }
    [MaxLength(500)] public string? CustomerNote { get; set; }
    [MaxLength(200)] public string? ProofFileName { get; set; }
    [MaxLength(50)] public string? ProofContentType { get; set; }
    public byte[]? ProofContent { get; set; }
}
