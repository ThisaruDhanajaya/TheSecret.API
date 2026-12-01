using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

namespace CatalogSampleImport;

public static class ImportChecks
{
    public static async Task RunAsync(string manifestPath)
    {
        var database = "TheSecret_CatalogImport_" + Guid.NewGuid().ToString("N");
        var temporary = Path.Combine(Path.GetTempPath(), "secret-catalog-import-checks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer($@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True").Options;
        var checks = 0;
        void Check(bool condition, string name) { if (!condition) throw new InvalidOperationException("FAILED: " + name); checks++; Console.WriteLine("PASS " + name); }
        try
        {
            await using (var setup = new ApplicationDbContext(options))
            {
                await setup.Database.MigrateAsync();
                setup.Categories.Add(new Category { Name = "CAKES", Slug = "cakes", Description = "Existing category, preserve exactly", DisplayOrder = 7 });
                setup.Products.Add(new Product { Name = "Existing product", SKU = "KEEP-001", Price = 3456, StockQuantity = 9, Description = "Preserve existing product" });
                setup.Branches.Add(new Branch { Name = "Import test branch", Code = "TEST", City = "Colombo", Address = "Fixture address", IsActive = true, AllowDelivery = true, AllowPickup = true });
                await setup.SaveChangesAsync();
            }
            CatalogPlan plan;
            await using (var preview = new ApplicationDbContext(options))
            {
                var importer = new CatalogImporter(preview, temporary, Path.Combine(temporary, "images"), manifestPath);
                plan = await importer.PrepareAsync();
                Check(plan.ProductsToAdd == 100 && plan.ExistingProductCount == 1 && plan.ExpectedProductCount == 101, "preview adds 100 to the existing product count");
                Check(await preview.Products.CountAsync() == 1 && await preview.Categories.CountAsync() == 1, "preview does not write database rows");
                Check(!Directory.Exists(Path.Combine(temporary, "images")), "preview does not copy files into API media storage");
                Check(plan.Entities.Single(e => e.Kind == "Category" && e.Key == "cakes").Action == "Reuse unchanged", "matching existing category is reused without renaming");
            }
            await using (var changed = new ApplicationDbContext(options)) { changed.Products.Single().Price = 3457; await changed.SaveChangesAsync(); }
            await using (var stale = new ApplicationDbContext(options))
            {
                try { await new CatalogImporter(stale, temporary, Path.Combine(temporary, "images"), manifestPath).ApplyApprovedAsync(plan, plan.PlanHash); throw new InvalidOperationException("Stale approval was accepted."); }
                catch (InvalidOperationException e) when (e.Message.StartsWith("Catalog, assets or database changed")) { Check(await stale.Products.CountAsync() == 1, "stale approval cannot import changed data"); }
            }
            await using (var applying = new ApplicationDbContext(options))
            {
                var importer = new CatalogImporter(applying, temporary, Path.Combine(temporary, "images"), manifestPath);
                plan = await importer.PrepareAsync();
                try { await importer.ApplyApprovedAsync(plan, "wrong"); throw new InvalidOperationException("Invalid confirmation was accepted."); }
                catch (InvalidOperationException e) when (e.Message.StartsWith("Apply requires")) { Check(await applying.Products.CountAsync() == 1, "apply requires the reviewed hash"); }
                await importer.ApplyApprovedAsync(plan, plan.PlanHash);
            }
            await using (var verification = new ApplicationDbContext(options))
            {
                Check(await verification.Products.CountAsync() == 101, "exactly 100 new products are imported");
                var original = await verification.Products.SingleAsync(p => p.SKU == "KEEP-001");
                Check(original.Name == "Existing product" && original.Price == 3457 && original.StockQuantity == 9 && original.Description == "Preserve existing product", "existing product fields are preserved");
                var category = await verification.Categories.SingleAsync(c => c.Slug == "cakes");
                Check(category.Name == "CAKES" && category.Description == "Existing category, preserve exactly" && category.DisplayOrder == 7, "existing category fields are preserved");
                var added = await verification.Products.Where(p => p.SKU!.StartsWith("TSCAT26-")).ToListAsync();
                Check(added.Count == 100 && added.All(p => p.IsActive && p.HasVariants && p.BranchInventoryEnabled), "new products have published, variant and branch flags");
                Check(await verification.ProductVariants.CountAsync() == 400 && await verification.ProductVariantImages.CountAsync() == 400, "all products have four illustrated variants");
                Check(await verification.Set<ProductImage>().CountAsync() == 200 && await verification.ProductVideos.CountAsync() == 100, "two photos and a video are attached to each product");
                Check(await verification.ProductContentSections.CountAsync() == 300 && await verification.ProductSpecifications.CountAsync() == 700, "highlights, brand stories, A+ content and specifications are saved");
                Check(await verification.Set<ProductAttributeValue>().CountAsync() == 200, "every product has filterable attribute assignments");
                var subcategories = await verification.SubCategories.ToDictionaryAsync(s => s.Id);
                var types = await verification.ProductTypes.ToDictionaryAsync(t => t.Id);
                Check(added.All(p => subcategories[p.SubCategoryId!.Value].CategoryId == p.CategoryId && types[p.ProductTypeId!.Value].SubCategoryId == p.SubCategoryId), "all category, subcategory and type relationships match");
                var variantStock = await verification.ProductVariants.GroupBy(v => v.ProductId).Select(g => new { ProductId = g.Key, Stock = g.Sum(v => v.StockQuantity) }).ToDictionaryAsync(x => x.ProductId, x => x.Stock);
                var assignments = await verification.BranchProducts.ToDictionaryAsync(p => p.ProductId);
                Check(added.All(p => p.StockQuantity == variantStock[p.Id] && assignments[p.Id].StockQuantity == p.StockQuantity && assignments[p.Id].ReservedQuantity == 0), "product, variant and branch inventory totals agree");
            }
            await using (var repeated = new ApplicationDbContext(options))
            {
                var importer = new CatalogImporter(repeated, temporary, Path.Combine(temporary, "images"), manifestPath);
                var second = await importer.PrepareAsync();
                Check(second.ProductsToAdd == 0 && second.ProductsAlreadyImported == 100, "a repeated run skips previously imported products");
                await importer.ApplyApprovedAsync(second, second.PlanHash);
                Check(await repeated.Products.CountAsync() == 101 && await repeated.ProductVariants.CountAsync() == 400 && await repeated.ProductVideos.CountAsync() == 100, "repeated import does not duplicate products or content");
            }
            Console.WriteLine(JsonSerializer.Serialize(new { passed = true, checks, database = "Isolated disposable LocalDB database", existingStoreDatabaseChanged = false }, CatalogJson.Options));
        }
        finally
        {
            await using var cleanup = new ApplicationDbContext(options);
            if (!database.StartsWith("TheSecret_CatalogImport_") || cleanup.Database.GetDbConnection().Database != database) throw new InvalidOperationException("Unexpected test database; cleanup refused.");
            await cleanup.Database.EnsureDeletedAsync();
            var resolved = Path.GetFullPath(temporary);
            var root = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(resolved).StartsWith("secret-catalog-import-checks-", StringComparison.Ordinal) && Directory.Exists(resolved)) Directory.Delete(resolved, recursive: true);
        }
    }
}
