
using TheSecret.Models.DTOs.Reports;

namespace TheSecret.Services.Interfaces;

public interface IReportService
{
    Task<IReadOnlyList<SalesReportResponse>>
        GetSalesAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductSalesReportResponse>>
        GetProductSalesAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentReportResponse>>
        GetPaymentsAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeliveryReportResponse>>
        GetDeliveriesAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default);
}
