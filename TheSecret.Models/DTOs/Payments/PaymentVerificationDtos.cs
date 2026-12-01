
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Payments;

public sealed record PaymentOptionsResponse(bool CodAllowed, string? CodReason, bool BankTransferAllowed, bool CardAllowed,
    decimal? CodTotal = null, decimal? BankTransferTotal = null, decimal CodFee = 0);

public sealed record PaymentConfiguration(TheSecret.Models.Configuration.BankTransferSettings BankTransfer,
    TheSecret.Models.Configuration.CodSettings CashOnDelivery);

public sealed record BankTransferInstructionsResponse(
    string BankName, string AccountName, string AccountNumber, string BranchName, string Instructions = "");

public sealed record PendingPaymentResponse(
    AdminPaymentResponse Payment, string? BankClaimStatus, string? CustomerReference,
    DateTime? SubmittedAt, string? AdminNote,
    string? SenderName = null, DateTime? TransferDate = null, string? CustomerNote = null, string? ProofFileName = null);

public sealed record BankProofSubmission(string SenderName, DateTime TransferDate, string? Reference,
    string? Note, string FileName, string ContentType, byte[] Content);
public sealed record BankProofFile(string FileName, string ContentType, byte[] Content);

public sealed record PendingPaymentsResponse(
    IReadOnlyList<PendingPaymentResponse> Items, int TotalCount, int Page, int PageSize);

public sealed class SubmitBankReferenceRequest
{
    [Required, MaxLength(150)]
    public string Reference { get; set; } = "";
}

public sealed class VerifyBankPaymentRequest
{
    [Required, MaxLength(150)]
    public string BankTransactionId { get; set; } = "";

    [Range(typeof(decimal), "0.01", "999999999999")]
    public decimal ConfirmedAmount { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }
}

public sealed class RejectBankPaymentRequest
{
    [Required, MaxLength(500)]
    public string Reason { get; set; } = "";
}

public sealed class ConfirmCodPaymentRequest
{
    [Range(typeof(decimal), "0.01", "999999999999")]
    public decimal CollectedAmount { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }
}
