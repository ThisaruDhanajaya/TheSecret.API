
using TheSecret.Models.DTOs.Payments;

namespace TheSecret.Services.Interfaces;

public interface IPaymentService
{
    Task<PaymentResponse> SubmitProofAsync(int orderId, int userId, BankProofSubmission proof);
    Task<BankProofFile> GetProofAsync(int paymentId, int userId, bool asAdmin = false);
    Task<PaymentOptionsResponse> GetOptionsAsync(int orderId, int userId);
    Task<PaymentResponse> InitiateAsync(
        int userId,
        InitiatePaymentRequest request);

    Task<PaymentResponse?> GetByOrderAsync(
        int orderId,
        int userId);

    Task<PaymentResponse> SelectCodAsync(
        int orderId,
        int userId);

    Task<PaymentResponse> SubmitBankReferenceAsync(
        int orderId,
        int userId,
        SubmitBankReferenceRequest request);

    Task<PaymentResponse> VerifyBankAsync(
        int paymentId,
        int adminId,
        VerifyBankPaymentRequest request);

    Task<PaymentResponse> RejectBankAsync(
        int paymentId,
        int adminId,
        RejectBankPaymentRequest request);

    Task<PaymentResponse> ConfirmCodAsync(
        int paymentId,
        int adminId,
        ConfirmCodPaymentRequest request);

    Task<List<AdminPaymentResponse>> GetPendingPaymentsAsync();

    Task<PendingPaymentsResponse> GetPendingPaymentsAsync(
        int page, int pageSize, CancellationToken cancellationToken = default);

    Task<BankTransferInstructionsResponse> GetBankTransferInstructionsAsync();
    Task<PaymentConfiguration> GetConfigurationAsync(int adminId);
    Task<PaymentConfiguration> UpdateConfigurationAsync(int adminId, PaymentConfiguration configuration);

}

