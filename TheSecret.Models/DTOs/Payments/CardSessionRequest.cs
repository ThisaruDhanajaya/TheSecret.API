using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace TheSecret.Models.DTOs.Payments;

// Sensitive card fields belong to the gateway SDK and are deliberately excluded.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CardSessionRequest
{
    [Range(1, int.MaxValue)] public int OrderId { get; init; }
    [Range(typeof(decimal), "0.01", "999999999999")] public decimal ExpectedAmount { get; init; }
    [Required, MaxLength(150)] public string BillingName { get; init; } = "";
    [Required, EmailAddress, MaxLength(255)] public string BillingEmail { get; init; } = "";
}

public sealed record CardCheckoutSession(PaymentResponse Payment, bool Sandbox, IReadOnlyDictionary<string, string> Fields);
public sealed record CardProviderConfiguration(string Provider, bool Configured, IReadOnlyList<string> SupportedNetworks);
