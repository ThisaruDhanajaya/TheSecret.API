using System.Text.Json.Nodes;
using Xunit;
using Xunit.Sdk;

namespace TheSecret.Tests;

public sealed class CompatibilityGuardTests
{
    [Theory]
    [InlineData("remove-legacy-parameter")]
    [InlineData("change-legacy-type")]
    [InlineData("change-pagination-limit")]
    [InlineData("require-status")]
    [InlineData("remove-existing-method")]
    [InlineData("remove-original-dto-property")]
    public void OpenApiGuardRejectsBreakingChanges(string mutation)
    {
        var original = JsonNode.Parse(ReviewedCompatibility.Baseline("openapi.json"))!;
        var current = ReviewedCompatibility.ReviewedOpenApi(original);
        var operation = current["paths"]!["/api/admin/reviews"]!["get"]!;
        var parameters = operation["parameters"]!.AsArray();
        switch (mutation)
        {
            case "remove-legacy-parameter": parameters.RemoveAt(0); break;
            case "change-legacy-type": parameters[0]!["schema"]!["type"] = "string"; break;
            case "change-pagination-limit": parameters[2]!["schema"]!["maximum"] = 10; break;
            case "require-status": parameters[3]!["required"] = true; break;
            case "remove-existing-method": current["paths"]!["/api/admin/reviews"]!.AsObject().Remove("get"); break;
            case "remove-original-dto-property": current["components"]!["schemas"]!["BannerRequest"]!["properties"]!.AsObject().Remove("imageUrl"); break;
        }
        Assert.ThrowsAny<XunitException>(() => ReviewedCompatibility.AssertOpenApi(original, current));
    }

    [Theory]
    [InlineData("remove-original-column")]
    [InlineData("change-type")]
    [InlineData("tighten-nullability")]
    [InlineData("remove-reviewed-column")]
    [InlineData("remove-reviewed-foreign-key")]
    [InlineData("weaken-unique-index")]
    [InlineData("unreviewed-column")]
    [InlineData("unreviewed-table")]
    public void SchemaGuardRejectsBreakingOrUnreviewedChanges(string mutation)
    {
        var baseline = ReviewedCompatibility.Baseline("schema.sql");
        var (tables, other) = ReviewedCompatibility.ReviewedSchema(baseline);
        switch (mutation)
        {
            case "remove-original-column": tables["MarketingBanners"] = tables["MarketingBanners"].Where(l => !l.StartsWith("[Title]")).ToArray(); break;
            case "change-type": tables["MarketingBanners"] = tables["MarketingBanners"].Select(l => l.Replace("[Title] nvarchar(150)", "[Title] nvarchar(149)")).ToArray(); break;
            case "tighten-nullability": tables["MarketingBanners"] = tables["MarketingBanners"].Select(l => l.Replace("[Subtitle] nvarchar(500) NULL", "[Subtitle] nvarchar(500) NOT NULL")).ToArray(); break;
            case "remove-reviewed-column": tables["MarketingBanners"] = tables["MarketingBanners"].Where(l => !l.StartsWith("[IsFullImage]")).ToArray(); break;
            case "remove-reviewed-foreign-key": tables["Products"] = tables["Products"].Where(l => !l.StartsWith("CONSTRAINT [FK_Products_Vendors_")).ToArray(); break;
            case "weaken-unique-index":
                var index = Assert.Single(other, s => s.StartsWith("CREATE UNIQUE INDEX [IX_CartItems_CartId_ProductId_ProductVariantId]"));
                other.Remove(index); other.Add(index.Replace("CREATE UNIQUE INDEX", "CREATE INDEX")); break;
            case "unreviewed-column": tables["MarketingBanners"] = tables["MarketingBanners"].Append("[Unreviewed] int NULL").ToArray(); break;
            case "unreviewed-table": tables.Add("Unreviewed", ["[Id] int NOT NULL"]); break;
        }
        var sql = string.Join("\nGO\n", tables.Select(t => $"CREATE TABLE [{t.Key}] (\n{string.Join(",\n", t.Value)}\n);").Concat(other));
        Assert.ThrowsAny<XunitException>(() => ReviewedCompatibility.AssertSchema(baseline, sql));
    }
}
