
using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class ReportExportService : IReportExportService
{
    private readonly IReportService _reports;

    public ReportExportService(IReportService reports)
    {
        _reports = reports;
    }

    private static string CsvCell(object? value)
    {
        var text = Convert.ToString(
            value, CultureInfo.InvariantCulture) ?? "";

        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    private static byte[] CsvBytes(IEnumerable<string[]> rows, CancellationToken cancellationToken)
    {
        var sb = new StringBuilder();

        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sb.Append(string.Join(",", row.Select(CsvCell))).Append("\r\n");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var encoding = new UTF8Encoding(true);
        return encoding.GetPreamble().Concat(encoding.GetBytes(sb.ToString())).ToArray();
    }

    private static string SafeText(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var trimmed = value.AsSpan().TrimStart();
        return (value[0] is '\t' or '\r' or '\n'
            || (!trimmed.IsEmpty && trimmed[0] is '=' or '+' or '-' or '@')) ? "'" + value : value;
    }

    private static byte[] ExcelBytes(Action<IXLWorksheet> fill, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Report");

        fill(sheet);

        var range = sheet.RangeUsed();
        if (range != null)
        {
            range.FirstRow().Style.Font.Bold = true;
            range.SetAutoFilter();
            sheet.Columns().AdjustToContents();
        }

        using var stream = new MemoryStream();
        cancellationToken.ThrowIfCancellationRequested();
        workbook.SaveAs(stream);
        cancellationToken.ThrowIfCancellationRequested();
        return stream.ToArray();
    }

    public async Task<byte[]> ExportSalesCsvAsync(
        DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        var data = await _reports.GetSalesAsync(start, end, cancellationToken);

        var rows = new List<string[]>
        {
            new[] { "Date", "Orders", "Total Sales (LKR)" }
        };

        rows.AddRange(data.Select(x => new[]
        {
            x.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            x.OrderCount.ToString(CultureInfo.InvariantCulture),
            x.TotalSales.ToString("0.00", CultureInfo.InvariantCulture)
        }));

        return CsvBytes(rows, cancellationToken);
    }

    public async Task<byte[]> ExportSalesExcelAsync(
        DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        var data = await _reports.GetSalesAsync(start, end, cancellationToken);

        return ExcelBytes(ws =>
        {
            ws.Cell(1, 1).Value = "Date";
            ws.Cell(1, 2).Value = "Orders";
            ws.Cell(1, 3).Value = "Total Sales (LKR)";

            int row = 2;

            foreach (var x in data)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ws.Cell(row, 1).Value = x.Date;
                ws.Cell(row, 1).Style.DateFormat.Format = "yyyy-mm-dd";
                ws.Cell(row, 2).Value = x.OrderCount;
                ws.Cell(row, 3).Value = x.TotalSales;
                row++;
            }

            ws.Column(3).Style.NumberFormat.Format = "#,##0.00";
        }, cancellationToken);
    }

    public async Task<byte[]> ExportProductsCsvAsync(
        DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        var data = await _reports.GetProductSalesAsync(start, end, cancellationToken);

        var rows = new List<string[]>
        {
            new[] { "Product ID", "Product Name", "Quantity", "Revenue (LKR)" }
        };

        rows.AddRange(data.Select(x => new[]
        {
            x.ProductId.ToString(CultureInfo.InvariantCulture),
            SafeText(x.ProductName),
            x.QuantitySold.ToString(CultureInfo.InvariantCulture),
            x.Revenue.ToString("0.00", CultureInfo.InvariantCulture)
        }));

        return CsvBytes(rows, cancellationToken);
    }

    public async Task<byte[]> ExportProductsExcelAsync(
        DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        var data = await _reports.GetProductSalesAsync(start, end, cancellationToken);

        return ExcelBytes(ws =>
        {
            ws.Cell(1, 1).Value = "Product ID";
            ws.Cell(1, 2).Value = "Product Name";
            ws.Cell(1, 3).Value = "Quantity";
            ws.Cell(1, 4).Value = "Revenue (LKR)";

            int row = 2;

            foreach (var x in data)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ws.Cell(row, 1).Value = x.ProductId;

                // Explicitly write product names as text.
                var nameCell = ws.Cell(row, 2);
                nameCell.Style.NumberFormat.Format = "@";
                nameCell.Value = x.ProductName;

                ws.Cell(row, 3).Value = x.QuantitySold;
                ws.Cell(row, 4).Value = x.Revenue;
                row++;
            }

            ws.Column(4).Style.NumberFormat.Format = "#,##0.00";
        }, cancellationToken);
    }

    public async Task<byte[]> ExportPaymentsCsvAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        var data = await _reports.GetPaymentsAsync(start, end, cancellationToken);
        return CsvBytes(new[] { new[] { "Payment Method", "Transactions", "Total Amount (LKR)" } }.Concat(data.Select(row => new[]
        {
            SafeText(row.PaymentMethod), row.TransactionCount.ToString(CultureInfo.InvariantCulture),
            row.TotalAmount.ToString("0.00", CultureInfo.InvariantCulture)
        })), cancellationToken);
    }

    public async Task<byte[]> ExportDeliveriesCsvAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        var data = await _reports.GetDeliveriesAsync(start, end, cancellationToken);
        return CsvBytes(new[] { new[] { "Delivery Method", "Deliveries", "Delivery Revenue (LKR)" } }.Concat(data.Select(row => new[]
        {
            SafeText(row.DeliveryMethod), row.DeliveryCount.ToString(CultureInfo.InvariantCulture),
            row.DeliveryRevenue.ToString("0.00", CultureInfo.InvariantCulture)
        })), cancellationToken);
    }
}
