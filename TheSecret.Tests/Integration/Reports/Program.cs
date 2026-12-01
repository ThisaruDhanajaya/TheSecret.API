using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.DTOs.Reports;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

var connection = $@"Server=(localdb)\MSSQLLocalDB;Database=TheSecret_ReportChecks_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
var start = Utc(10);
var end = Utc(12);
var checks = 0;
Process? api = null;
try
{
    var exportFixture = new ExportFixtureReports();
    var fixtureExport = new ReportExportService(exportFixture);
    var originalCulture = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        using var forwardedCancellation = new CancellationTokenSource();
        var salesCsv = await fixtureExport.ExportSalesCsvAsync(start, end, forwardedCancellation.Token);
        var salesCells = ParseCsv(salesCsv);
        Check(salesCsv.Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }), "CSV includes UTF-8 BOM");
        Check(salesCells[0].SequenceEqual(new[] { "Date", "Orders", "Total Sales (LKR)" })
            && salesCells[1].SequenceEqual(new[] { "2026-01-10", "7", "1234.56" }), "CSV dates and decimals are invariant under a comma-decimal culture");
        Check(exportFixture.LastToken == forwardedCancellation.Token, "export forwards cancellation to the report service");
        var productCells = ParseCsv(await fixtureExport.ExportProductsCsvAsync(start, end));
        Check(productCells[1][1] == ExportFixtureReports.Names[0], "CSV round-trips Sinhala, commas, quotes, and multiline names");
        Check(productCells[1][2] == "3000000000" && productCells[1][3] == "1234.56", "CSV preserves 64-bit quantities and decimal amounts");
        Check(productCells.Skip(2).All(row => row[1].StartsWith('\'')), "formula-like text, whitespace prefixes, and control prefixes are neutralized");
        var paymentCells = ParseCsv(await fixtureExport.ExportPaymentsCsvAsync(start, end));
        Check(paymentCells[1][0] == "'=1+1" && paymentCells[1][2] == "-12.50", "text formulas are neutralized while numeric negative amounts remain numeric");
        var deliveryCells = ParseCsv(await fixtureExport.ExportDeliveriesCsvAsync(start, end));
        Check(deliveryCells[1][0] == "Own, \"Fleet\"", "delivery method quotes and commas round-trip");
        exportFixture.Empty = true;
        Check(ParseCsv(await fixtureExport.ExportSalesCsvAsync(start, end)).Count == 1, "empty export contains a valid header row");
        using var cancelledExport = new CancellationTokenSource(); cancelledExport.Cancel();
        await Throws<OperationCanceledException>(() => fixtureExport.ExportSalesCsvAsync(start, end, cancelledExport.Token), "empty export still honors cancellation");
    }
    finally { CultureInfo.CurrentCulture = originalCulture; }

    await db.Database.MigrateAsync();
    var service = new ReportService(db);
    Check((await service.GetSalesAsync(start, end)).Count == 0, "empty sales report returns an empty list");
    Check((await service.GetProductSalesAsync(start, end)).Count == 0, "empty product report returns an empty list");
    Check((await service.GetPaymentsAsync(start, end)).Count == 0, "empty payment report returns an empty list");
    Check((await service.GetDeliveriesAsync(start, end)).Count == 0, "empty delivery report returns an empty list");
    var user = new User { FullName = "Fixture", Email = "fixture@example.test", PasswordHash = "fixture" };
    db.Users.Add(user); await db.SaveChangesAsync();
    var address = new Address { UserId = user.Id, RecipientName = "Fixture", PhoneNumber = "0112345678", AddressLine1 = "Fixture", City = "Colombo" };
    var a = new Product(0, "Current catalog A", null, 100m, 100);
    var b = new Product(0, "Current catalog B", null, 50m, 100);
    db.AddRange(address, a, b); await db.SaveChangesAsync();
    var first = Order(10, "Delivered", (a, "Snapshot A", 2, 100m), (b, "Snapshot B", 2, 50m));
    var second = Order(11, "Processing", (a, "Old A", 1, 50m));
    var cancelledOrder = Order(10, "Cancelled", (a, "Snapshot A", 10, 100m));
    var pending = Order(10, "Pending", (a, "Snapshot A", 5, 100m));
    var before = Order(9, "Delivered", (b, "Snapshot B", 1, 70m));
    var after = Order(12, "Delivered", (a, "Snapshot A", 1, 80m));
    var undated = Order(11, "Delivered", (b, "Snapshot B", 1, 30m));
    db.Orders.AddRange(first, second, cancelledOrder, pending, before, after, undated); await db.SaveChangesAsync();
    db.Payments.AddRange(
        Payment(first, 150m, "Card", Utc(11)), Payment(first, 150m, "Card", Utc(11)),
        Payment(second, 50m, "Card", end), Payment(cancelledOrder, 1000m, "Cash", start),
        Payment(pending, 500m, "Card", start, "Pending"), Payment(before, 70m, "Cash", start),
        Payment(after, 80m, "Card", end), Payment(undated, 30m, "Card", null));
    db.Deliveries.AddRange(
        Delivery(first, "Own", 25m, start), Delivery(second, "External", 40m, Utc(11)),
        Delivery(cancelledOrder, "Own", 99m, start, "Pending"), Delivery(pending, "Own", 10m, null),
        Delivery(before, "Own", 20m, Utc(9)), Delivery(after, "Own", 30m, end), Delivery(undated, "Own", 15m, Utc(11)));
    await db.SaveChangesAsync();
    var sales = await service.GetSalesAsync(start, end);
    Check(sales.Count == 2 && sales[0].Date == start && sales[0].Date.Kind == DateTimeKind.Utc
        && sales[0].OrderCount == 1 && sales[0].TotalSales == 300m, "sales aggregate each paid order once despite multiple payments");
    Check(sales[1].OrderCount == 2 && sales[1].TotalSales == 80m && sales.Sum(row => row.TotalSales) == 380m,
        "sales exclude cancelled/unpaid orders and honor inclusive start/exclusive end");
    var products = await service.GetProductSalesAsync(start, end);
    Check(products.Count == 3 && products[0] is { ProductName: "Snapshot B", QuantitySold: 3, Revenue: 130m }, "product report ranks captured line-item sales without multiplying payments");
    Check(products.Single(row => row.ProductName == "Snapshot A").Revenue == 200m
        && products.Single(row => row.ProductName == "Old A").Revenue == 50m, "historical product names and captured line totals are retained");
    var payments = await service.GetPaymentsAsync(start, end);
    Check(payments.Single(row => row.PaymentMethod == "Card") is { TransactionCount: 2, TotalAmount: 300m }, "payments use PaidAt and exclude undated, unpaid, and upper-bound transactions");
    Check(payments.Single(row => row.PaymentMethod == "Cash") is { TransactionCount: 2, TotalAmount: 1070m }
        && payments.Sum(row => row.TotalAmount) == 1370m, "payment totals include actual paid transactions independently of order creation/status");
    var deliveries = await service.GetDeliveriesAsync(start, end);
    Check(deliveries.Single(row => row.DeliveryMethod == "Own") is { DeliveryCount: 2, DeliveryRevenue: 40m }, "deliveries require Delivered status and in-range DeliveredAt");
    Check(deliveries.Single(row => row.DeliveryMethod == "External") is { DeliveryCount: 1, DeliveryRevenue: 40m }, "delivery fees group by delivery method");
    await Throws<ArgumentException>(() => service.GetSalesAsync(end, start), "reversed service ranges are rejected");
    using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
    await Throws<OperationCanceledException>(() => service.GetSalesAsync(start, end, cancellation.Token), "sales honors cancellation");
    await Throws<OperationCanceledException>(() => service.GetProductSalesAsync(start, end, cancellation.Token), "products honor cancellation");
    await Throws<OperationCanceledException>(() => service.GetPaymentsAsync(start, end, cancellation.Token), "payments honor cancellation");
    await Throws<OperationCanceledException>(() => service.GetDeliveriesAsync(start, end, cancellation.Token), "deliveries honor cancellation");

    var apiRoot = FindApiRoot();
    var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
    var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    var processStart = new ProcessStartInfo("dotnet") { WorkingDirectory = TestPaths.ApiRoot, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    processStart.ArgumentList.Add(TestPaths.ApiAssembly);
    processStart.ArgumentList.Add("--urls"); processStart.ArgumentList.Add($"http://127.0.0.1:{port}");
    processStart.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    processStart.Environment["ConnectionStrings__DefaultConnection"] = connection;
    processStart.Environment["Jwt__SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    processStart.Environment["Auth__Admin__Email"] = "reports-admin@example.test";
    processStart.Environment["Auth__Admin__Password"] = password;
    api = Process.Start(processStart) ?? throw new Exception("Could not start API.");
    var stdout = api.StandardOutput.ReadToEndAsync(); var stderr = api.StandardError.ReadToEndAsync();
    using var client = new HttpClient(new HttpClientHandler { UseCookies = false, UseProxy = false }) { BaseAddress = new($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(5) };
    for (var attempt = 0; ; attempt++)
    {
        if (api.HasExited) throw new Exception("API exited: " + await stderr + await stdout);
        try { using var ready = await client.GetAsync("api/admin/reports/sales"); break; }
        catch (HttpRequestException) when (attempt < 100) { await Task.Delay(100); }
    }
    var range = "?start=" + Uri.EscapeDataString("2026-01-10T05:30:00+05:30") + "&end=" + Uri.EscapeDataString("2026-01-12T05:30:00+05:30");
    var routes = new[] { "sales", "products", "payments", "deliveries" };
    foreach (var route in routes)
    {
        using var response = await client.GetAsync("api/admin/reports/" + route + range);
        Check(response.StatusCode == HttpStatusCode.Unauthorized, $"anonymous {route} returns 401");
        using var exportResponse = await client.GetAsync("api/admin/reports/export/" + route + "/csv" + range);
        Check(exportResponse.StatusCode == HttpStatusCode.Unauthorized, $"anonymous {route} CSV export returns 401");
    }
    using (var registered = await client.PostAsJsonAsync("api/auth/register", new { fullName = "Customer", email = "reports-customer@example.test", password })) registered.EnsureSuccessStatusCode();
    client.DefaultRequestHeaders.Authorization = new("Bearer", await Login("reports-customer@example.test"));
    foreach (var route in routes)
    {
        using var response = await client.GetAsync("api/admin/reports/" + route + range);
        Check(response.StatusCode == HttpStatusCode.Forbidden, $"customer {route} returns 403");
        using var exportResponse = await client.GetAsync("api/admin/reports/export/" + route + "/csv" + range);
        Check(exportResponse.StatusCode == HttpStatusCode.Forbidden, $"customer {route} CSV export returns 403");
    }
    client.DefaultRequestHeaders.Authorization = new("Bearer", await Login("reports-admin@example.test"));
    foreach (var route in routes)
    {
        using var response = await client.GetAsync("api/admin/reports/" + route + range);
        Check(response.StatusCode == HttpStatusCode.OK, $"admin {route} returns 200");
        if (route == "sales")
        {
            var rows = await response.Content.ReadFromJsonAsync<SalesReportResponse[]>();
            Check(rows is { Length: 2 } && rows.Sum(row => row.TotalSales) == 380m, "HTTP timezone offsets normalize to the correct UTC boundaries");
        }
        using var invalid = await client.GetAsync("api/admin/reports/" + route + "?start=2026-01-12T00:00:00Z&end=2026-01-10T00:00:00Z");
        Check(invalid.StatusCode == HttpStatusCode.BadRequest, $"{route} rejects reversed ranges with 400");
        using var exportResponse = await client.GetAsync("api/admin/reports/export/" + route + "/csv" + range);
        Check(exportResponse.StatusCode == HttpStatusCode.OK
            && exportResponse.Content.Headers.ContentType?.MediaType == "text/csv"
            && exportResponse.Content.Headers.ContentType?.CharSet == "utf-8"
            && exportResponse.Content.Headers.ContentDisposition?.DispositionType == "attachment"
            && exportResponse.Content.Headers.ContentDisposition?.ToString().Contains($"the-secret-{route}.csv") == true
            && exportResponse.Headers.CacheControl?.NoStore == true, $"admin {route} export has correct download and no-cache headers");
        var exportCells = ParseCsv(await exportResponse.Content.ReadAsByteArrayAsync());
        var expectedRows = route == "products" ? 4 : 3;
        Check(exportCells.Count == expectedRows
            && (route != "sales" || exportCells[1].SequenceEqual(new[] { "2026-01-10", "1", "300.00" })), $"{route} CSV uses the actual SQL report results");
        using var missingExportDates = await client.GetAsync("api/admin/reports/export/" + route + "/csv");
        Check(missingExportDates.StatusCode == HttpStatusCode.BadRequest, $"{route} CSV requires dates");
        using var reversedExportDates = await client.GetAsync("api/admin/reports/export/" + route + "/csv?start=2026-01-12T00:00:00Z&end=2026-01-10T00:00:00Z");
        Check(reversedExportDates.StatusCode == HttpStatusCode.BadRequest, $"{route} CSV rejects reversed dates");
    }
    foreach (var invalid in new[] { "", "?end=2026-01-12T00:00:00Z", "?start=2026-01-10T00:00:00Z", "?start=invalid&end=2026-01-12T00:00:00Z", "?start=2026-01-10T00:00:00Z&end=2026-01-10T00:00:00Z" })
    {
        using var response = await client.GetAsync("api/admin/reports/sales" + invalid);
        Check(response.StatusCode == HttpStatusCode.BadRequest, "missing, malformed, or equal report dates return 400");
    }
    using (var response = await client.GetAsync("api/admin/reports/summary")) Check(response.StatusCode == HttpStatusCode.NotFound, "unrequested summary endpoint is not exposed");
    Console.WriteLine($"Passed {checks} report and CSV-export checks against an isolated SQL database.");

    async Task<string> Login(string email)
    {
        using var response = await client.PostAsJsonAsync("api/auth/token", new { email, password }); response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!.AccessToken;
    }

    Order Order(int day, string status, params (Product Product, string Name, int Quantity, decimal Price)[] items) => new()
    {
        UserId = user.Id, AddressId = address.Id, CreatedAt = Utc(day), Status = status,
        TotalAmount = items.Sum(item => item.Quantity * item.Price),
        Items = items.Select(item => new OrderItem { ProductId = item.Product.Id, ProductName = item.Name, Quantity = item.Quantity, UnitPrice = item.Price, LineTotal = item.Quantity * item.Price }).ToList()
    };
}
finally
{
    if (api is not null) { if (!api.HasExited) { api.Kill(entireProcessTree: true); await api.WaitForExitAsync(); } api.Dispose(); }
    await db.Database.EnsureDeletedAsync(); Console.WriteLine("Removed isolated report test database.");
}

void Check(bool condition, string name)
{
    if (!condition) throw new Exception("Failed: " + name);
    checks++; Console.WriteLine("PASS: " + name);
}
async Task Throws<TException>(Func<Task> action, string name) where TException : Exception
{
    try { await action(); } catch (TException) { Check(true, name); return; }
    throw new Exception("Expected " + typeof(TException).Name + ": " + name);
}
static DateTime Utc(int day) => new(2026, 1, day, 0, 0, 0, DateTimeKind.Utc);
static Payment Payment(Order order, decimal amount, string method, DateTime? paidAt, string status = "Paid") => new() { OrderId = order.Id, Amount = amount, Method = method, PaidAt = paidAt, Status = status };
static Delivery Delivery(Order order, string method, decimal fee, DateTime? deliveredAt, string status = "Delivered") => new() { OrderId = order.Id, DeliveryMethod = method, DeliveryFee = fee, DeliveredAt = deliveredAt, Status = status };
static string FindApiRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null) { if (File.Exists(Path.Combine(directory.FullName, "TheSecret.API", "TheSecret.API.csproj"))) return Path.Combine(directory.FullName, "TheSecret.API"); directory = directory.Parent; }
    throw new DirectoryNotFoundException("TheSecret.API.csproj was not found.");
}

static List<string[]> ParseCsv(byte[] bytes)
{
    using var reader = new StringReader(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
    using var parser = new TextFieldParser(reader) { TextFieldType = FieldType.Delimited, HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = false };
    parser.SetDelimiters(",");
    var rows = new List<string[]>();
    while (!parser.EndOfData) rows.Add(parser.ReadFields()!);
    return rows;
}

sealed class ExportFixtureReports : IReportService
{
    public static readonly string[] Names = ["කේක්, \"Gift\"\r\nBox", "=1+1", "+1+1", "-1+1", "@SUM(A1)", "  =1+1", "\t=1+1", "\r=1+1", "\n=1+1"];
    public bool Empty { get; set; }
    public CancellationToken LastToken { get; private set; }
    public Task<IReadOnlyList<SalesReportResponse>> GetSalesAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default)
    {
        LastToken = cancellationToken;
        return Task.FromResult<IReadOnlyList<SalesReportResponse>>(Empty ? [] : [new() { Date = new(2026, 1, 10), OrderCount = 7, TotalSales = 1234.56m }]);
    }
    public Task<IReadOnlyList<ProductSalesReportResponse>> GetProductSalesAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ProductSalesReportResponse>>(Names.Select((name, index) => new ProductSalesReportResponse { ProductId = index + 1, ProductName = name, QuantitySold = 3_000_000_000L, Revenue = 1234.56m }).ToArray());
    public Task<IReadOnlyList<PaymentReportResponse>> GetPaymentsAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PaymentReportResponse>>([new() { PaymentMethod = "=1+1", TransactionCount = 1, TotalAmount = -12.50m }]);
    public Task<IReadOnlyList<DeliveryReportResponse>> GetDeliveriesAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DeliveryReportResponse>>([new() { DeliveryMethod = "Own, \"Fleet\"", DeliveryCount = 1, DeliveryRevenue = 12.50m }]);
}
