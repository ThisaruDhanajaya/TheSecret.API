
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Payments;

public sealed class InitiatePaymentRequest
{
    [Range(1, int.MaxValue)]
    public int OrderId { get; init; }

    [Required]
    public string PaymentMethod { get; init; } = "";
    public decimal? ExpectedAmount { get; init; }
}
