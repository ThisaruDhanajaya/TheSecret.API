namespace TheSecret.Models.DTOs.Payments;

public sealed record AdminPaymentResponse(
    int Id, int OrderId, string CustomerName, decimal Amount, string Currency,
    string Method, string Status, string? TransactionReference,
    DateTime CreatedAt, DateTime? PaidAt);
