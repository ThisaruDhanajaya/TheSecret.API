using TheSecret.Models.DTOs.Payments;

namespace TheSecret.Services.Interfaces;

// Implement with a hosted gateway SDK. Only verified server notifications may settle a payment.
// Never accept PAN, CVV or expiry in this contract.
public interface ICardPaymentProvider
{
    bool IsConfigured { get; }
    IReadOnlyList<string> SupportedNetworks { get; }
    Task<CardCheckoutSession> CreateSessionAsync(CardSessionRequest request, int customerId);
    Task HandleNotificationAsync(IReadOnlyDictionary<string, string> fields);
}
