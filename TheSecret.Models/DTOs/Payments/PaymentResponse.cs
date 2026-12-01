
namespace TheSecret.Models.DTOs.Payments;

public sealed class PaymentResponse
{
    public int PaymentId { get; init; }

    public int OrderId { get; init; }

    public decimal Amount { get; init; }

    public string Currency { get; init; } = "LKR";

    public string Method { get; init; } = "";

    public string Status { get; init; } = "";

    public string? CheckoutUrl { get; init; }
    public string? BankClaimStatus { get; init; }
    public string? RejectionReason { get; init; }
    public string? ProofFileName { get; init; }
    public string? SenderName { get; init; }
    public DateTime? TransferDate { get; init; }
    public string? CustomerReference { get; init; }
    public DateTime? SubmittedAt { get; init; }
}
