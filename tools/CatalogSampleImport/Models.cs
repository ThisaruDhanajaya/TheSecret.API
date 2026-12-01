using System.Text.Json;

namespace CatalogSampleImport;

public static class CatalogJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };
}
public sealed class CatalogManifest
{
    public string BatchId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Currency { get; set; } = "";
    public bool PublishAfterApproval { get; set; }
    public string MediaNotice { get; set; } = "";
    public List<CategorySeed> Categories { get; set; } = [];
    public Dictionary<string, MediaSeed> Media { get; set; } = [];
    public List<ProductSeed> Products { get; set; } = [];
}
public sealed class CategorySeed
{
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Description { get; set; } = "";
    public int DisplayOrder { get; set; }
}
public sealed class MediaSeed
{
    public string File { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Source { get; set; } = "";
    public bool Illustrative { get; set; }
}
public sealed class ProductSeed
{
    public string Key { get; set; } = "";
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Subcategory { get; set; } = "";
    public string Type { get; set; } = "";
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public bool IsCustomizable { get; set; }
    public string Description { get; set; } = "";
    public List<string> ImageKeys { get; set; } = [];
    public string VideoKey { get; set; } = "";
    public List<string> ColorValues { get; set; } = [];
    public List<string> SizeValues { get; set; } = [];
    public Dictionary<string, string> Attributes { get; set; } = [];
    public List<SpecificationSeed> Specifications { get; set; } = [];
    public List<string> Highlights { get; set; } = [];
    public StorySeed BrandStory { get; set; } = new();
    public string Care { get; set; } = "";
    public List<VariantSeed> Variants { get; set; } = [];
}
public sealed class SpecificationSeed
{
    public string Name { get; set; } = "";
    public string Value { get; set; } = "";
}
public sealed class StorySeed
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
}
public sealed class VariantSeed
{
    public string Sku { get; set; } = "";
    public string Color { get; set; } = "";
    public string Size { get; set; } = "";
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public string ImageKey { get; set; } = "";
}
public sealed class EntityChange
{
    public string Kind { get; set; } = "";
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string ParentKey { get; set; } = "";
    public string Action { get; set; } = "";
    public int? ExistingId { get; set; }
    public List<string> Values { get; set; } = [];
    public bool UseForVariants { get; set; }
}
public sealed class ProductChange
{
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Subcategory { get; set; } = "";
    public string Type { get; set; } = "";
    public string Action { get; set; } = "";
    public int? ExistingId { get; set; }
    public decimal Price { get; set; }
    public int VariantCount { get; set; }
    public int StockQuantity { get; set; }
}
public sealed class CatalogPlan
{
    public string BatchId { get; set; } = "";
    public DateTime PreparedAtUtc { get; set; }
    public string ManifestPath { get; set; } = "";
    public string ManifestHash { get; set; } = "";
    public string DatabaseSnapshotHash { get; set; } = "";
    public string PlanHash { get; set; } = "";
    public string DatabaseName { get; set; } = "";
    public int ExistingProductCount { get; set; }
    public int ProductsToAdd { get; set; }
    public int ProductsAlreadyImported { get; set; }
    public int ExpectedProductCount { get; set; }
    public int BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public bool Publish { get; set; }
    public string MediaNotice { get; set; } = "";
    public Dictionary<string, int> Distribution { get; set; } = [];
    public Dictionary<string, int> RowsToAdd { get; set; } = [];
    public List<EntityChange> Entities { get; set; } = [];
    public List<ProductChange> Products { get; set; } = [];
}
