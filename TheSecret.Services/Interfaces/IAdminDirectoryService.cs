using TheSecret.Models.DTOs.Users;
using TheSecret.Models.DTOs.Payments;

namespace TheSecret.Services.Interfaces;

public interface IAdminDirectoryService
{
    Task<IReadOnlyList<AdminCustomerResponse>> CustomersAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AdminPaymentResponse>> PaymentsAsync(CancellationToken cancellationToken);
}
