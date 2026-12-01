
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/reports/export")]
public sealed class AdminReportExportsController : ControllerBase
{
    private readonly IReportExportService _service;

    public AdminReportExportsController(
        IReportExportService service)
    {
        _service = service;
    }

    private static bool Invalid(
        DateTimeOffset start,
        DateTimeOffset end)
        => start == default || end == default || start >= end;

    [HttpGet("sales/csv")]
    public async Task<IActionResult> SalesCsv(
        [FromQuery] DateTimeOffset start,
        [FromQuery] DateTimeOffset end, CancellationToken cancellationToken)
    {
        if (Invalid(start, end))
            return BadRequest("Invalid date range.");

        var bytes = await _service.ExportSalesCsvAsync(
            start.UtcDateTime, end.UtcDateTime, cancellationToken);

        return Download(bytes, "text/csv; charset=utf-8",
            "the-secret-sales.csv");
    }

    [HttpGet("sales/excel")]
    public async Task<IActionResult> SalesExcel(
        [FromQuery] DateTimeOffset start,
        [FromQuery] DateTimeOffset end, CancellationToken cancellationToken)
    {
        if (Invalid(start, end))
            return BadRequest("Invalid date range.");

        var bytes = await _service.ExportSalesExcelAsync(
            start.UtcDateTime, end.UtcDateTime, cancellationToken);

        return Download(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "the-secret-sales.xlsx");
    }

    [HttpGet("products/csv")]
    public async Task<IActionResult> ProductsCsv(
        [FromQuery] DateTimeOffset start,
        [FromQuery] DateTimeOffset end, CancellationToken cancellationToken)
    {
        if (Invalid(start, end))
            return BadRequest("Invalid date range.");

        var bytes = await _service.ExportProductsCsvAsync(
            start.UtcDateTime, end.UtcDateTime, cancellationToken);

        return Download(bytes, "text/csv; charset=utf-8",
            "the-secret-products.csv");
    }

    [HttpGet("products/excel")]
    public async Task<IActionResult> ProductsExcel(
        [FromQuery] DateTimeOffset start,
        [FromQuery] DateTimeOffset end, CancellationToken cancellationToken)
    {
        if (Invalid(start, end))
            return BadRequest("Invalid date range.");

        var bytes = await _service.ExportProductsExcelAsync(
            start.UtcDateTime, end.UtcDateTime, cancellationToken);

        return Download(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "the-secret-products.xlsx");
    }
    [HttpGet("payments/csv")]
    public async Task<IActionResult> PaymentsCsv([FromQuery] DateTimeOffset start,
        [FromQuery] DateTimeOffset end, CancellationToken cancellationToken)
    {
        if (Invalid(start, end)) return BadRequest("Invalid date range.");
        var bytes = await _service.ExportPaymentsCsvAsync(start.UtcDateTime, end.UtcDateTime, cancellationToken);
        return Download(bytes, "text/csv; charset=utf-8", "the-secret-payments.csv");
    }

    [HttpGet("deliveries/csv")]
    public async Task<IActionResult> DeliveriesCsv([FromQuery] DateTimeOffset start,
        [FromQuery] DateTimeOffset end, CancellationToken cancellationToken)
    {
        if (Invalid(start, end)) return BadRequest("Invalid date range.");
        var bytes = await _service.ExportDeliveriesCsvAsync(start.UtcDateTime, end.UtcDateTime, cancellationToken);
        return Download(bytes, "text/csv; charset=utf-8", "the-secret-deliveries.csv");
    }

    private FileContentResult Download(byte[] bytes, string contentType, string fileName)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        return File(bytes, contentType, fileName);
    }
}
