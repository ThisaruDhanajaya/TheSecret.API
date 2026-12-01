using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using CatalogSampleImport;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

try
{
    string? Value(string key) { var index = Array.IndexOf(args, key); return index >= 0 && index + 1 < args.Length ? args[index + 1] : null; }
    var manifest = Path.GetFullPath(Value("--manifest") ?? throw new ArgumentException("Pass --manifest <catalog.json>. Default behavior is preview only."));
    var apiRoot = Path.GetFullPath(Value("--api-root") ?? throw new ArgumentException("Pass --api-root <TheSecret.API project folder>."));
    if (args.Contains("--self-test")) { await ImportChecks.RunAsync(manifest); return; }
    var settings = new ConfigurationBuilder().SetBasePath(apiRoot).AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", optional: true)
        .AddUserSecrets("0c2d8dc5-5e1f-4adc-8352-8b58da64e37a").AddEnvironmentVariables().Build();
    var connection = settings.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("The API database connection is not configured.");
    var images = Path.GetFullPath(settings["Media:ImageDirectory"] ?? Path.Combine(apiRoot, "App_Data", "uploads", "images"));
    var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options;
    await using var db = new ApplicationDbContext(options);
    if (args.Contains("--inspect"))
    {
        var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection);
        var safeConnection = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder
        {
            DataSource = builder.DataSource, InitialCatalog = builder.InitialCatalog,
            IntegratedSecurity = builder.IntegratedSecurity, Encrypt = builder.Encrypt,
            TrustServerCertificate = builder.TrustServerCertificate
        };
        await db.Database.OpenConnectionAsync();
        var sql = db.Database.GetDbConnection();
        await using var identity = sql.CreateCommand();
        identity.CommandText = "SELECT DB_NAME(), CONVERT(nvarchar(128), SERVERPROPERTY('ServerName'))";
        string database, server;
        await using (var reader = await identity.ExecuteReaderAsync())
        {
            await reader.ReadAsync(); database = reader.GetString(0); server = reader.GetString(1);
        }
        var tables = new List<string>();
        await using var list = sql.CreateCommand();
        list.CommandText = "SELECT QUOTENAME(s.name)+'.'+QUOTENAME(t.name) FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id ORDER BY s.name,t.name";
        await using (var reader = await list.ExecuteReaderAsync())
            while (await reader.ReadAsync()) tables.Add(reader.GetString(0));
        var counts = new Dictionary<string, long>();
        foreach (var table in tables)
        {
            await using var count = sql.CreateCommand();
            count.CommandText = "SELECT COUNT_BIG(*) FROM " + table;
            counts[table] = Convert.ToInt64(await count.ExecuteScalarAsync());
        }
        var report = new { inspectedAtUtc = DateTime.UtcNow, database, server, sanitizedConnection = safeConnection.ConnectionString,
            authentication = builder.IntegratedSecurity ? "Windows integrated" : "Configured credentials (redacted)", tableCounts = counts };
        var reportFile = Path.GetFullPath(Value("--out") ?? Path.Combine(Path.GetDirectoryName(manifest)!, "database-inspection.json"));
        await File.WriteAllTextAsync(reportFile, JsonSerializer.Serialize(report, CatalogJson.Options));
        Console.WriteLine(JsonSerializer.Serialize(report, CatalogJson.Options));
        return;
    }
    var importer = new CatalogImporter(db, apiRoot, images, manifest);
    if (!args.Contains("--apply"))
    {
        var branch = int.TryParse(Value("--branch-id"), out var branchId) ? branchId : (int?)null;
        var plan = await importer.PrepareAsync(branch);
        var target = Path.GetFullPath(Value("--out") ?? Path.Combine(Path.GetDirectoryName(manifest)!, "plan.json"));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await File.WriteAllTextAsync(target, JsonSerializer.Serialize(plan, CatalogJson.Options));
        Console.WriteLine(JsonSerializer.Serialize(new { mode = "Preview only — database unchanged", plan = target, plan.ExistingProductCount, plan.ProductsToAdd, plan.ProductsAlreadyImported, plan.ExpectedProductCount, plan.BranchName, plan.PlanHash, plan.RowsToAdd }, CatalogJson.Options));
        return;
    }
    var approvedFile = Value("--approved-plan") ?? throw new ArgumentException("Pass --approved-plan <reviewed plan.json>.");
    var confirmation = Value("--confirm") ?? throw new ArgumentException("Pass --confirm <exact reviewed plan hash>. Nothing was imported.");
    var approved = JsonSerializer.Deserialize<CatalogPlan>(await File.ReadAllTextAsync(approvedFile), CatalogJson.Options) ?? throw new InvalidOperationException("Invalid approved plan.");
    if (Path.GetFullPath(approved.ManifestPath) != manifest) throw new InvalidOperationException("Use the manifest referenced by the approved plan.");
    var applied = await importer.ApplyApprovedAsync(approved, confirmation);
    var skuList = importer.ReadManifest().Products.Select(p => p.Sku).ToList();
    var records = await db.Products.AsNoTracking().Where(p => skuList.Contains(p.SKU!)).OrderBy(p => p.SKU).Select(p => new { p.Id, p.SKU, p.Name, p.IsActive }).ToListAsync();
    var receipt = new { appliedAtUtc = DateTime.UtcNow, reviewedPlanHash = approved.PlanHash, applied.ProductsToAdd, applied.ProductsAlreadyImported, applied.ExpectedProductCount, records };
    var receiptFile = Path.Combine(Path.GetDirectoryName(manifest)!, "import-receipt.json");
    await File.WriteAllTextAsync(receiptFile, JsonSerializer.Serialize(receipt, CatalogJson.Options));
    Console.WriteLine(JsonSerializer.Serialize(new { mode = "Applied approved plan", receipt = receiptFile, applied.ProductsToAdd, applied.ProductsAlreadyImported, totalProducts = applied.ExpectedProductCount }, CatalogJson.Options));
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    Environment.ExitCode = 1;
}
