using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.Models.DTOs;
using TheSecret.Services.Implementations;
using TheSecret.Utility.Responses;
using Xunit;

namespace TheSecret.Tests;

public class CatalogContentTests
{
    private static async Task<ApplicationDbContext> Database()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Categories.AddRange(new Category { Id = 1, Name = "Gifts", Slug = "gifts", IsActive = true }, new Category { Id = 2, Name = "Cakes", Slug = "cakes", IsActive = true });
        db.SubCategories.Add(new SubCategory { Id = 1, CategoryId = 1, Name = "Toys", Slug = "toys", IsActive = true });
        db.ProductTypes.Add(new ProductType { Id = 1, SubCategoryId = 1, Name = "Teddy", Slug = "teddy", IsActive = true });
        db.Products.AddRange(new Product { Id = 1, Name = "Teddy", CategoryId = 1, SubCategoryId = 1, ProductTypeId = 1, Price = 1000, StockQuantity = 10 }, new Product { Id = 2, Name = "Cake", CategoryId = 2, Price = 2000, StockQuantity = 5 });
        await db.SaveChangesAsync(); return db;
    }
    [Fact]
    public async Task AttributesInheritCategoryScopeAndValidateChoices()
    {
        using var db = await Database(); var service = new CatalogAttributeService(db);
        var material = await service.SaveAsync(null, new() { CategoryId = 1, Name = "Material", Values = ["Cotton", "Silk", "Cotton"] });
        Assert.Equal(2, material.Values.Count);
        await service.SaveProductValuesAsync(1, [new() { AttributeId = material.Id, Value = "Cotton" }]);
        Assert.Equal("Cotton", Assert.Single(await service.ProductValuesAsync(1)).Value);
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveProductValuesAsync(2, [new() { AttributeId = material.Id, Value = "Cotton" }]));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveProductValuesAsync(1, [new() { AttributeId = material.Id, Value = "Unknown" }]));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveAsync(null, new() { CategoryId = 2, SubCategoryId = 1, Name = "Size", Values = ["Small"] }));
        Assert.Equal("Material", Assert.Single(await service.PublicSpecificationsAsync(1)).Name);
        await service.SaveProductValuesAsync(1, []);
        Assert.Empty(await service.ProductValuesAsync(1));
    }
    [Fact]
    public async Task ScopedAttributeDoesNotApplyToOtherSubcategoriesOrTypes()
    {
        using var db = await Database(); var service = new CatalogAttributeService(db);
        var a = await service.SaveAsync(null, new() { CategoryId = 1, SubCategoryId = 1, ProductTypeId = 1, Name = "Occasion", Values = ["Birthday"] });
        await service.SaveProductValuesAsync(1, [new() { AttributeId = a.Id, Value = "Birthday" }]);
        var product = await db.Products.FindAsync(1); product!.ProductTypeId = null; await db.SaveChangesAsync();
        Assert.Empty(await service.PublicSpecificationsAsync(1));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveProductValuesAsync(1, [new() { AttributeId = a.Id, Value = "Birthday" }]));
    }
    [Fact]
    public async Task FacetsOnlyExposePublishedProductsAndValidValues()
    {
        using var db = await Database(); var service = new CatalogAttributeService(db);
        var attribute = await service.SaveAsync(null, new() { CategoryId = 1, Name = "Material", Values = ["Cotton", "Silk"] });
        await service.SaveProductValuesAsync(1, [new() { AttributeId = attribute.Id, Value = "Cotton" }]);
        var json = JsonSerializer.SerializeToElement(await service.FacetsAsync());
        var facet = json.EnumerateArray().Single(f => f.GetProperty("key").GetString() == "attribute:" + attribute.Id);
        Assert.Equal("Cotton", Assert.Single(facet.GetProperty("values").EnumerateArray()).GetProperty("value").GetString());
        db.Products.Single(p => p.Id == 1).IsActive = false; await db.SaveChangesAsync();
        json = JsonSerializer.SerializeToElement(await service.FacetsAsync());
        Assert.DoesNotContain(json.EnumerateArray(), f => f.GetProperty("key").GetString() == "attribute:" + attribute.Id);
    }
    [Fact]
    public async Task VariantsUseOwnPriceAndRejectForeignInactiveAndMissingSelections()
    {
        using var db = await Database(); var variants = new ProductVariantService(db);
        var option = await variants.CreateOptionAsync(1, new() { Name = "Color" });
        var red = await variants.AddOptionValueAsync(option.Id, new() { Value = "Red", ColorHex = "#ff0000" });
        var variant = await variants.CreateVariantAsync(1, new() { SKU = "TEDDY-RED", Price = 1250, StockQuantity = 3, OptionValueIds = [red.Id] });
        var product = db.Products.Single(p => p.Id == 1);
        Assert.Equal(3, product.StockQuantity);
        var selection = await VariantCommerce.ResolveAsync(db, product, variant.Id, 2);
        Assert.Equal(1250, selection.Price); Assert.Contains("Red", selection.Label);
        await Assert.ThrowsAsync<ApiException>(() => VariantCommerce.ResolveAsync(db, product, null, 1));
        await Assert.ThrowsAsync<ApiException>(() => VariantCommerce.ResolveAsync(db, product, variant.Id, 4));
        await Assert.ThrowsAsync<ApiException>(() => VariantCommerce.ResolveAsync(db, db.Products.Single(p => p.Id == 2), variant.Id, 1));
        await variants.DeleteVariantAsync(variant.Id);
        Assert.Equal(0, product.StockQuantity);
        await Assert.ThrowsAsync<ApiException>(() => VariantCommerce.ResolveAsync(db, product, variant.Id, 1));
    }
    [Fact]
    public async Task ProductSectionsRespectPublicationAndDisplayOrder()
    {
        using var db = await Database(); var service = new ProductEnhancedService(db);
        await service.AddSectionAsync(1, new() { SectionType = "Highlights", Title = "Highlights", ContentJson = "{\"items\":[\"Soft cotton\"]}", SortOrder = 2 }, default);
        await service.AddSectionAsync(1, new() { SectionType = "BrandStory", Title = "Our story", SortOrder = 1 }, default);
        await service.AddSectionAsync(1, new() { Title = "Draft", IsActive = false }, default);
        var published = await service.GetSectionsAsync(1, true, default);
        Assert.Equal(2, published.Count); Assert.Equal("Our story", published[0].Title);
        Assert.Equal(3, (await service.GetSectionsAsync(1, false, default)).Count);
        await Assert.ThrowsAsync<ArgumentException>(() => service.AddSectionAsync(1, new() { ContentJson = "[]" }, default));
        await Assert.ThrowsAsync<ArgumentException>(() => service.AddVideoAsync(1, new() { Title = "Unsafe", VideoUrl = "http://example.test/video.mp4" }, default));
        var video = await service.AddVideoAsync(1, new() { Title = "Unboxing", VideoType = "Uploaded", VideoUrl = "/uploads/product-videos/" + new string('a',32) + ".mp4" }, default);
        Assert.Equal("Uploaded", video.VideoType);
        await Assert.ThrowsAsync<ArgumentException>(() => service.AddVideoAsync(1, new() { Title = "Invalid", VideoType = "Uploaded", VideoUrl = "/uploads/product-videos/../secret.mp4" }, default));
    }
}
