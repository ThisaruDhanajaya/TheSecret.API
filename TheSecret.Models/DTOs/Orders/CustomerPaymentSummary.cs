namespace TheSecret.Models.DTOs.Orders;

public sealed record CustomerPaymentSummary(int PaymentId, string Method, string Status, string? BankClaimStatus, string? ProofFileName);
