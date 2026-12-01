
namespace TheSecret.Services.Interfaces;

public interface IReportExportService
{
    Task<byte[]> ExportSalesCsvAsync(
        DateTime start, DateTime end, CancellationToken cancellationToken = default);

    Task<byte[]> ExportSalesExcelAsync(
        DateTime start, DateTime end, CancellationToken cancellationToken = default);

    Task<byte[]> ExportProductsCsvAsync(
        DateTime start, DateTime end, CancellationToken cancellationToken = default);

    Task<byte[]> ExportProductsExcelAsync(
        DateTime start, DateTime end, CancellationToken cancellationToken = default);

    Task<byte[]> ExportPaymentsCsvAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default);
    Task<byte[]> ExportDeliveriesCsvAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default);
}
