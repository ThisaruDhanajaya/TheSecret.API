using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

namespace CatalogSampleImport;

public sealed class CatalogImporter(ApplicationDbContext db, string apiRoot, string imageRoot, string manifestPath)
{
    public static string Slug(string value) => Regex.Replace(value.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
    public static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Key(string category, string? subcategory = null, string? type = null) => string.Join('/', new[] { category, subcategory, type }.Where(x => x is not null).Select(x => Slug(x!)));
    private readonly string manifestFolder = Path.GetDirectoryName(Path.GetFullPath(manifestPath))!;
    public CatalogManifest ReadManifest() => JsonSerializer.Deserialize<CatalogManifest>(File.ReadAllText(manifestPath), CatalogJson.Options) ?? throw new InvalidOperationException("Invalid catalog manifest.");

    private string AssetPath(MediaSeed media)
    {
        var assets = Path.GetFullPath(Path.Combine(manifestFolder, "assets")) + Path.DirectorySeparatorChar;
        var resolved = Path.GetFullPath(Path.Combine(manifestFolder, media.File));
        if (!resolved.StartsWith(assets, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Catalog assets must stay inside the manifest's assets folder.");
        return resolved;
    }
    private void Validate(CatalogManifest manifest)
    {
        var expected = new Dictionary<string, int> { ["Cakes"] = 25, ["Flowers"] = 20, ["Chocolates"] = 15, ["Gift Combos"] = 15, ["Personalized Gifts"] = 15, ["Gift Boxes"] = 10 };
        if (manifest.BatchId != "secret-catalog-v1" || manifest.Currency != "LKR" || manifest.Products.Count != 100 || manifest.Categories.Count != 6)
            throw new InvalidOperationException("Expected the reviewed six-category, 100-product LKR sample catalog.");
        foreach (var distribution in expected)
            if (manifest.Products.Count(p => p.Category == distribution.Key) != distribution.Value || manifest.Categories.Count(c => c.Name == distribution.Key) != 1)
                throw new InvalidOperationException("Unexpected category distribution: " + distribution.Key);
        if (manifest.Products.Select(p => p.Sku).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 100 || manifest.Products.Select(p => p.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 100)
            throw new InvalidOperationException("Sample product names and SKUs must be unique.");
        var variantSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var product in manifest.Products)
        {
            if (!product.Sku.StartsWith("TSCAT26-", StringComparison.Ordinal) || product.Sku.Length > 70 || product.Name.Length is < 3 or > 150 || product.Price <= 0 || string.IsNullOrWhiteSpace(product.Subcategory) || string.IsNullOrWhiteSpace(product.Type))
                throw new InvalidOperationException("Invalid product fields: " + product.Sku);
            if (!product.Description.Contains("[Sample batch: " + manifest.BatchId + "]", StringComparison.Ordinal) || product.Specifications.Count < 6 || product.Highlights.Count < 4 || product.Attributes.Count < 2)
                throw new InvalidOperationException("Missing product content: " + product.Sku);
            if (product.ImageKeys.Distinct().Count() < 2 || product.ImageKeys.Any(key => !manifest.Media.TryGetValue(key, out var media) || media.Kind != "image") || !manifest.Media.TryGetValue(product.VideoKey, out var video) || video.Kind != "video")
                throw new InvalidOperationException("Missing photos or video: " + product.Sku);
            if (product.ColorValues.Count != 2 || product.SizeValues.Count != 2 || product.Variants.Count != 4 || product.Variants.Select(v => (v.Color, v.Size)).Distinct().Count() != 4 || product.StockQuantity != product.Variants.Sum(v => v.StockQuantity))
                throw new InvalidOperationException("Expected four color/size combinations with matching stock: " + product.Sku);
            foreach (var variant in product.Variants)
                if (!variantSkus.Add(variant.Sku) || variant.Sku.Length > 100 || variant.Price <= 0 || decimal.Round(variant.Price, 2) != variant.Price || variant.StockQuantity is < 1 or > 100 || !product.ColorValues.Contains(variant.Color) || !product.SizeValues.Contains(variant.Size) || !product.ImageKeys.Contains(variant.ImageKey))
                    throw new InvalidOperationException("Invalid variant: " + variant.Sku);
        }
        foreach (var media in manifest.Media.Values)
        {
            var source = AssetPath(media);
            if (!File.Exists(source) || Digest(File.ReadAllBytes(source)) != media.Sha256) throw new InvalidOperationException("Asset missing or changed: " + media.File);
            var extension = Path.GetExtension(source).ToLowerInvariant();
            if (media.Kind == "image" && (!new[] { ".png", ".jpg", ".webp" }.Contains(extension) || new FileInfo(source).Length > 5 * 1024 * 1024)) throw new InvalidOperationException("Invalid image asset: " + media.File);
            if (media.Kind == "video" && (extension != ".mp4" || new FileInfo(source).Length > 50 * 1024 * 1024)) throw new InvalidOperationException("Invalid video asset: " + media.File);
        }
    }

    public async Task<CatalogPlan> PrepareAsync(int? requestedBranchId = null)
    {
        var manifest = ReadManifest(); Validate(manifest);
        var products = await db.Products.AsNoTracking().OrderBy(p => p.Id).ToListAsync();
        var categories = await db.Categories.AsNoTracking().OrderBy(c => c.Id).ToListAsync();
        var subcategories = await db.SubCategories.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
        var types = await db.ProductTypes.AsNoTracking().OrderBy(t => t.Id).ToListAsync();
        var attributes = await db.Set<CatalogAttribute>().AsNoTracking().OrderBy(a => a.Id).ToListAsync();
        var branches = await db.Branches.AsNoTracking().OrderBy(b => b.Id).ToListAsync();
        var variantSkus = await db.ProductVariants.AsNoTracking().OrderBy(v => v.Id).Select(v => new { v.Id, v.ProductId, v.SKU, v.StockQuantity, v.Price, v.IsActive }).ToListAsync();
        var branch = branches.FirstOrDefault(b => b.IsActive && (b.AllowDelivery || b.AllowPickup) && (!requestedBranchId.HasValue || b.Id == requestedBranchId));
        if (branch is null) throw new InvalidOperationException("Choose an existing active fulfillment branch before importing sample inventory.");
        var snapshot = JsonSerializer.SerializeToUtf8Bytes(new { products, categories, subcategories, types, attributes, branches, variantSkus }, CatalogJson.Options);
        var plan = new CatalogPlan
        {
            BatchId = manifest.BatchId, PreparedAtUtc = DateTime.UtcNow, ManifestPath = Path.GetFullPath(manifestPath), ManifestHash = Digest(File.ReadAllBytes(manifestPath)),
            DatabaseSnapshotHash = Digest(snapshot), DatabaseName = db.Database.GetDbConnection().Database, ExistingProductCount = products.Count,
            BranchId = branch.Id, BranchName = branch.Name, Publish = manifest.PublishAfterApproval, MediaNotice = manifest.MediaNotice,
            Distribution = manifest.Products.GroupBy(p => p.Category).ToDictionary(g => g.Key, g => g.Count())
        };
        var categoryMap = new Dictionary<string, EntityChange>();
        var subcategoryMap = new Dictionary<string, EntityChange>();
        foreach (var category in manifest.Categories)
        {
            var matches = categories.Where(c => c.Slug.Equals(category.Slug, StringComparison.OrdinalIgnoreCase) || c.Name.Trim().Equals(category.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count > 1 || matches.Any(c => !c.IsActive)) throw new InvalidOperationException("Resolve ambiguous or inactive category before import: " + category.Name);
            var existing = matches.SingleOrDefault();
            var change = new EntityChange { Kind = "Category", Key = Key(category.Name), Name = category.Name, Action = existing is null ? "Add" : "Reuse unchanged", ExistingId = existing?.Id };
            categoryMap.Add(change.Key, change); plan.Entities.Add(change);
        }
        foreach (var group in manifest.Products.GroupBy(p => Key(p.Category, p.Subcategory)))
        {
            var seed = group.First(); var parent = categoryMap[Key(seed.Category)];
            var matches = subcategories.Where(s => parent.ExistingId.HasValue && s.CategoryId == parent.ExistingId && (s.Slug.Equals(Slug(seed.Subcategory), StringComparison.OrdinalIgnoreCase) || s.Name.Trim().Equals(seed.Subcategory, StringComparison.OrdinalIgnoreCase))).ToList();
            if (matches.Count > 1 || matches.Any(s => !s.IsActive)) throw new InvalidOperationException("Resolve ambiguous or inactive subcategory: " + group.Key);
            var existing = matches.SingleOrDefault();
            var change = new EntityChange { Kind = "Subcategory", Key = group.Key, ParentKey = parent.Key, Name = seed.Subcategory, Action = existing is null ? "Add" : "Reuse unchanged", ExistingId = existing?.Id };
            subcategoryMap.Add(change.Key, change); plan.Entities.Add(change);
        }
        foreach (var group in manifest.Products.GroupBy(p => Key(p.Category, p.Subcategory, p.Type)))
        {
            var seed = group.First(); var parent = subcategoryMap[Key(seed.Category, seed.Subcategory)];
            var matches = types.Where(t => parent.ExistingId.HasValue && t.SubCategoryId == parent.ExistingId && (t.Slug.Equals(Slug(seed.Type), StringComparison.OrdinalIgnoreCase) || t.Name.Trim().Equals(seed.Type, StringComparison.OrdinalIgnoreCase))).ToList();
            if (matches.Count > 1 || matches.Any(t => !t.IsActive)) throw new InvalidOperationException("Resolve ambiguous or inactive product type: " + group.Key);
            var existing = matches.SingleOrDefault();
            plan.Entities.Add(new EntityChange { Kind = "Product type", Key = group.Key, ParentKey = parent.Key, Name = seed.Type, Action = existing is null ? "Add" : "Reuse unchanged", ExistingId = existing?.Id });
        }
        void Define(string name, string scope, IEnumerable<string> values, bool variant)
        {
            var category = categoryMap[scope.Split('/')[0]];
            var subcategory = subcategoryMap.GetValueOrDefault(scope);
            var required = values.Distinct().ToList();
            var matches = attributes.Where(a => category.ExistingId.HasValue && a.CategoryId == category.ExistingId && a.SubCategoryId == subcategory?.ExistingId && (subcategory is null || subcategory.ExistingId.HasValue) && a.ProductTypeId == null && a.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
            var existing = matches.SingleOrDefault();
            if (existing is not null && (!existing.IsActive || !existing.IsFilterable || existing.UseForVariants != variant || required.Any(v => !existing.Values.Contains(v))))
                throw new InvalidOperationException("Existing attribute choices are incompatible and will not be overwritten: " + scope + "/" + name);
            plan.Entities.Add(new EntityChange { Kind = "Attribute", Key = scope + "/attribute:" + name, ParentKey = scope, Name = name, Action = existing is null ? "Add" : "Reuse unchanged", ExistingId = existing?.Id, Values = required, UseForVariants = variant });
        }
        foreach (var group in manifest.Products.GroupBy(p => Key(p.Category, p.Subcategory)))
        {
            Define("Color", group.Key, group.SelectMany(p => p.ColorValues), true);
            Define("Size", group.Key, group.SelectMany(p => p.SizeValues), true);
        }
        foreach (var group in manifest.Products.SelectMany(p => p.Attributes.Select(a => new { Product = p, Name = a.Key, Value = a.Value })).GroupBy(a => (Category: Key(a.Product.Category), a.Name)))
            Define(group.Key.Name, group.Key.Category, group.Select(a => a.Value), false);
        foreach (var product in manifest.Products)
        {
            var sameSku = products.Where(p => string.Equals(p.SKU, product.Sku, StringComparison.OrdinalIgnoreCase)).ToList();
            if (sameSku.Count > 1) throw new InvalidOperationException("Duplicate existing SKU: " + product.Sku);
            var existing = sameSku.SingleOrDefault();
            if (existing is not null && !(existing.Description ?? "").Contains("[Sample batch: " + manifest.BatchId + "]", StringComparison.Ordinal))
                throw new InvalidOperationException("SKU belongs to an existing non-sample product: " + product.Sku);
            if (existing is null && products.Any(p => p.Name.Trim().Equals(product.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A product with this name already exists. Choose a distinct sample name: " + product.Name);
            if (existing is null && product.Variants.Any(v => variantSkus.Any(old => old.SKU.Equals(v.Sku, StringComparison.OrdinalIgnoreCase))))
                throw new InvalidOperationException("A variant SKU is already in use: " + product.Sku);
            plan.Products.Add(new ProductChange { Sku = product.Sku, Name = product.Name, Category = product.Category, Subcategory = product.Subcategory, Type = product.Type, Price = product.Price, VariantCount = product.Variants.Count, StockQuantity = product.StockQuantity, Action = existing is null ? "Add" : "Skip already imported", ExistingId = existing?.Id });
        }
        var pending = manifest.Products.Where(p => plan.Products.Any(change => change.Sku == p.Sku && change.Action == "Add")).ToList();
        plan.ProductsToAdd = pending.Count; plan.ProductsAlreadyImported = 100 - pending.Count; plan.ExpectedProductCount = products.Count + pending.Count;
        plan.RowsToAdd = plan.Entities.Where(e => e.Action == "Add").GroupBy(e => e.Kind).ToDictionary(g => g.Key, g => g.Count());
        plan.RowsToAdd["Product"] = pending.Count; plan.RowsToAdd["Product image"] = pending.Sum(p => p.ImageKeys.Count);
        plan.RowsToAdd["Video"] = pending.Count; plan.RowsToAdd["Specification"] = pending.Sum(p => p.Specifications.Count + 1);
        plan.RowsToAdd["Content section"] = pending.Count * 3; plan.RowsToAdd["Product attribute value"] = pending.Sum(p => p.Attributes.Count);
        plan.RowsToAdd["Variant"] = pending.Sum(p => p.Variants.Count); plan.RowsToAdd["Variant image"] = pending.Sum(p => p.Variants.Count);
        plan.RowsToAdd["Product option"] = pending.Count * 2; plan.RowsToAdd["Product option value"] = pending.Sum(p => p.ColorValues.Count + p.SizeValues.Count);
        plan.RowsToAdd["Branch inventory assignment"] = pending.Count;
        plan.PlanHash = Digest(Encoding.UTF8.GetBytes(plan.BatchId + "\n" + plan.ManifestHash + "\n" + plan.DatabaseSnapshotHash + "\n" + plan.BranchId + "\n" + plan.Publish));
        return plan;
    }

    public async Task<CatalogPlan> ApplyApprovedAsync(CatalogPlan approved, string confirmation)
    {
        if (confirmation.Length != 64 || confirmation != approved.PlanHash) throw new InvalidOperationException("Apply requires the exact hash from the reviewed plan.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var current = await PrepareAsync(approved.BranchId);
        if (current.PlanHash != approved.PlanHash) throw new InvalidOperationException("Catalog, assets or database changed after preview. Prepare and review a new plan before applying.");
        if (current.ProductsToAdd == 0) { await transaction.CommitAsync(); return current; }
        var manifest = ReadManifest();
        var createdFiles = new List<string>(); var committed = false;
        try
        {
            var imageUrls = new Dictionary<string, string>(); var variantUrls = new Dictionary<string, string>(); var videoUrls = new Dictionary<string, string>();
            foreach (var (key, media) in manifest.Media)
            {
                var source = AssetPath(media); var name = media.Sha256[..32] + Path.GetExtension(source).ToLowerInvariant();
                if (media.Kind == "image")
                {
                    CopyAsset(source, Path.Combine(imageRoot, name), media.Sha256, createdFiles); imageUrls[key] = "/api/media/images/" + name;
                    CopyAsset(source, Path.Combine(apiRoot, "wwwroot", "uploads", "variants", name), media.Sha256, createdFiles); variantUrls[key] = "/uploads/variants/" + name;
                }
                else { CopyAsset(source, Path.Combine(apiRoot, "wwwroot", "uploads", "product-videos", name), media.Sha256, createdFiles); videoUrls[key] = "/uploads/product-videos/" + name; }
            }
            var ids = current.Entities.Where(e => e.ExistingId.HasValue).ToDictionary(e => e.Key, e => e.ExistingId!.Value);
            foreach (var change in current.Entities.Where(e => e.Action == "Add"))
            {
                object entity;
                if (change.Kind == "Category")
                {
                    var seed = manifest.Categories.Single(c => Key(c.Name) == change.Key);
                    var photo = manifest.Products.First(p => p.Category == seed.Name).ImageKeys[0];
                    entity = new Category { Name = seed.Name, Slug = seed.Slug, Description = seed.Description, DisplayOrder = seed.DisplayOrder, ImageUrl = imageUrls[photo], IsActive = true };
                }
                else if (change.Kind == "Subcategory") entity = new SubCategory { CategoryId = ids[change.ParentKey], Name = change.Name, Slug = Slug(change.Name), Description = "The Secret " + change.Name.ToLowerInvariant() + " sample collection.", IsActive = true };
                else if (change.Kind == "Product type") entity = new ProductType { SubCategoryId = ids[change.ParentKey], Name = change.Name, Slug = Slug(change.Name), Description = "Selectable " + change.Name.ToLowerInvariant() + ".", IsActive = true };
                else entity = new CatalogAttribute { CategoryId = ids[change.ParentKey.Split('/')[0]], SubCategoryId = change.ParentKey.Contains('/') ? ids[change.ParentKey] : null, Name = change.Name, Values = change.Values, UseForVariants = change.UseForVariants, IsFilterable = true, IsActive = true };
                db.Add(entity); await SaveNewRowsAsync();
                ids[change.Key] = (int)db.Entry(entity).Property("Id").CurrentValue!;
            }
            var branch = await db.Branches.AsNoTracking().SingleAsync(b => b.Id == current.BranchId);
            foreach (var seed in manifest.Products.Where(p => current.Products.Any(c => c.Sku == p.Sku && c.Action == "Add")))
            {
                var product = new Product { Name = seed.Name, SKU = seed.Sku, Description = seed.Description, Price = seed.Price, StockQuantity = seed.StockQuantity, CategoryId = ids[Key(seed.Category)], SubCategoryId = ids[Key(seed.Category, seed.Subcategory)], ProductTypeId = ids[Key(seed.Category, seed.Subcategory, seed.Type)], HasVariants = true, IsCustomizable = seed.IsCustomizable, IsActive = current.Publish, BranchInventoryEnabled = true, IsPerishable = false };
                product.Images = seed.ImageKeys.Select((image, index) => new ProductImage { ImageUrl = imageUrls[image], IsPrimary = index == 0, SortOrder = index }).ToList();
                product.BranchProducts.Add(new BranchProduct { BranchId = branch.Id, StockQuantity = seed.StockQuantity, ReservedQuantity = 0, IsAvailable = true, AllowPickup = branch.AllowPickup, AllowHomeDelivery = branch.AllowDelivery });
                db.Products.Add(product); await SaveNewRowsAsync();
                var color = new ProductOption { ProductId = product.Id, Name = "Color", IsRequired = true, DisplayOrder = 0, Values = seed.ColorValues.Select((value, index) => new ProductOptionValue { Value = value, ColorHex = ColorHex(value), DisplayOrder = index, ImageUrl = variantUrls[seed.Variants.First(v => v.Color == value).ImageKey] }).ToList() };
                var size = new ProductOption { ProductId = product.Id, Name = "Size", IsRequired = true, DisplayOrder = 1, Values = seed.SizeValues.Select((value, index) => new ProductOptionValue { Value = value, DisplayOrder = index }).ToList() };
                db.ProductOptions.AddRange(color, size); await SaveNewRowsAsync();
                foreach (var variant in seed.Variants)
                {
                    var valueIds = new[] { color.Values.Single(v => v.Value == variant.Color).Id, size.Values.Single(v => v.Value == variant.Size).Id };
                    db.ProductVariants.Add(new ProductVariant { ProductId = product.Id, Name = variant.Color + " / " + variant.Size, SKU = variant.Sku, Price = variant.Price, StockQuantity = variant.StockQuantity, CombinationKey = string.Join('-', valueIds.Order()), IsActive = true, Values = valueIds.Select(id => new ProductVariantValue { ProductOptionValueId = id }).ToList(), Images = [new ProductVariantImage { ImageUrl = variantUrls[variant.ImageKey], IsPrimary = true, DisplayOrder = 0 }] });
                }
                foreach (var (name, value) in seed.Attributes) db.Set<ProductAttributeValue>().Add(new ProductAttributeValue { ProductId = product.Id, AttributeId = ids[Key(seed.Category) + "/attribute:" + name], Value = value });
                foreach (var (spec, index) in seed.Specifications.Select((spec, index) => (spec, index))) db.ProductSpecifications.Add(new ProductSpecification { ProductId = product.Id, Name = spec.Name, Value = spec.Value, SortOrder = index });
                db.ProductSpecifications.Add(new ProductSpecification { ProductId = product.Id, Name = "Care and storage", Value = seed.Care, SortOrder = seed.Specifications.Count });
                db.ProductVideos.Add(new ProductVideo { ProductId = product.Id, Title = seed.Category + ": sample photo showcase", VideoType = "Uploaded", VideoUrl = videoUrls[seed.VideoKey], ThumbnailUrl = imageUrls[seed.ImageKeys[0]], Description = "A four-second illustrative collection photo showcase.", DurationSeconds = 4, IsActive = true, SortOrder = 0 });
                db.ProductContentSections.AddRange(new ProductContentSection { ProductId = product.Id, SectionType = "Highlights", Title = "Why choose " + seed.Name, Description = "Useful choices and gifting details at a glance.", ContentJson = JsonSerializer.Serialize(new { items = seed.Highlights }), SortOrder = 0 }, new ProductContentSection { ProductId = product.Id, SectionType = "ImageWithText", Title = "Designed for thoughtful gifting", Description = "Choose your finish and size, check availability and add a personal message. " + seed.Description, ImageUrl = imageUrls[seed.ImageKeys[1]], SortOrder = 1 }, new ProductContentSection { ProductId = product.Id, SectionType = "BrandStory", Title = seed.BrandStory.Title, Description = seed.BrandStory.Description, ImageUrl = imageUrls[seed.ImageKeys[0]], SortOrder = 2 });
                await SaveNewRowsAsync();
            }
            if (await db.Products.CountAsync() != current.ExpectedProductCount) throw new InvalidOperationException("Unexpected product count. The transaction will be rolled back.");
            if (db.ChangeTracker.Entries().Any(e => e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Import attempted to change an existing row.");
            await transaction.CommitAsync(); committed = true;
            return current;
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync();
                foreach (var file in createdFiles) if (File.Exists(file)) File.Delete(file);
            }
            throw;
        }
    }
    private async Task SaveNewRowsAsync()
    {
        db.ChangeTracker.DetectChanges();
        if (db.ChangeTracker.Entries().Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("This importer only inserts new rows; an update or deletion was blocked.");
        await db.SaveChangesAsync();
    }
    private static void CopyAsset(string source, string target, string expectedHash, List<string> created)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (File.Exists(target)) { if (Digest(File.ReadAllBytes(target)) != expectedHash) throw new InvalidOperationException("An existing media file has different contents."); return; }
        using (var input = File.OpenRead(source)) using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { created.Add(target); input.CopyTo(output); }
    }
    private static string? ColorHex(string value) => value switch { "Ivory" => "#FFFFF0", "Pink" => "#E9A5BC", "Blush" => "#E8B9B4", "Blue" => "#4D7EC4", "Red" => "#B8273A", "Yellow" => "#F2CC54", "Gold" => "#C7A24B", "White" => "#FFFFFF", "Black" => "#242424", "Natural" => "#B68B5D", _ => null };
}
