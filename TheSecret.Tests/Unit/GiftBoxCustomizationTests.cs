using Microsoft.EntityFrameworkCore;
using TheSecret.API.DTOs.GiftBoxes;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using Xunit;

namespace TheSecret.Tests;

public class GiftBoxCustomizationTests
{
    private static async Task<ApplicationDbContext> Database()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Products.AddRange(new Product { Id = 1, Name = "Chocolate", Price = 1500, StockQuantity = 10 },
            new Product { Id = 2, Name = "Teddy", Price = 2000, StockQuantity = 10 });
        await db.SaveChangesAsync();
        return db;
    }

    private static CreateGiftBoxTemplateDto Preset(bool customizable = true) => new()
    {
        Name = "Celebration box", Budget = 10000, MaxItems = 5, AllowCustomization = customizable,
        DefaultItems = [new() { ProductId = 1, Quantity = 2 }, new() { ProductId = 2, Quantity = 1 }]
    };

    private static SaveCustomGiftBoxDto Selection(int template, int chocolate = 2, bool teddy = true) => new()
    {
        GiftBoxTemplateId = template,
        Items = teddy ? [new() { ProductId = 1, Quantity = chocolate }, new() { ProductId = 2, Quantity = 1 }]
            : [new() { ProductId = 1, Quantity = chocolate }]
    };

    [Fact]
    public async Task AdminPresetPersistsAndCustomizableBoxAllowsChangedContents()
    {
        using var db = await Database();
        var service = new GiftBoxService(db);
        var template = await service.SaveTemplateAsync(null, Preset());
        db.ChangeTracker.Clear();
        var loaded = Assert.Single(await service.TemplatesAsync());
        Assert.True(loaded.AllowCustomization);
        Assert.Equal(2, loaded.DefaultItems.Count);
        var box = await service.SaveAsync("1", null, Selection(template.Id, 1, false));
        Assert.Single(box.Items);
        Assert.Equal(1500m, box.SelectedTotal);
    }

    [Fact]
    public async Task FixedBoxRejectsAddedRemovedAndChangedQuantitiesButAllowsGiftMessage()
    {
        using var db = await Database();
        var service = new GiftBoxService(db);
        var template = await service.SaveTemplateAsync(null, Preset(false));
        db.ChangeTracker.Clear();
        Assert.False(Assert.Single(await service.TemplatesAsync()).AllowCustomization);
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveAsync("1", null, Selection(template.Id, 1)));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveAsync("1", null, Selection(template.Id, 2, false)));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveAsync("1", null, Selection(template.Id, 3)));
        var selection = Selection(template.Id);
        selection.GiftMessage = "Happy birthday!";
        selection.RecipientName = "Recipient";
        var box = await service.SaveAsync("1", null, selection);
        Assert.Equal(5000m, box.SelectedTotal);
        Assert.Equal("Happy birthday!", box.GiftMessage);
        Assert.Equal("Submitted", (await service.SubmitAsync("1", box.Id)).Status);
    }

    [Fact]
    public async Task AdminCanReplacePresetAndToggleCustomization()
    {
        using var db = await Database();
        var service = new GiftBoxService(db);
        var template = await service.SaveTemplateAsync(null, Preset());
        var replacement = Preset(false);
        replacement.DefaultItems = [new() { ProductId = 2, Quantity = 2 }];
        await service.SaveTemplateAsync(template.Id, replacement);
        db.ChangeTracker.Clear();
        var loaded = Assert.Single(await service.TemplatesAsync());
        Assert.False(loaded.AllowCustomization);
        var item = Assert.Single(loaded.DefaultItems);
        Assert.Equal(2, item.ProductId);
        Assert.Equal(2, item.Quantity);
        Assert.Single(db.Set<GiftBoxDefaultItem>());
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("duplicate")]
    [InlineData("quantity")]
    [InlineData("capacity")]
    [InlineData("budget")]
    [InlineData("allowed")]
    [InlineData("stock")]
    [InlineData("inactive")]
    [InlineData("variant")]
    [InlineData("expired")]
    public async Task InvalidPresetsCannotBePublished(string scenario)
    {
        using var db = await Database();
        var service = new GiftBoxService(db);
        var preset = Preset(false);
        switch (scenario)
        {
            case "empty": preset.DefaultItems.Clear(); break;
            case "duplicate": preset.DefaultItems.Add(new() { ProductId = 1, Quantity = 1 }); break;
            case "quantity": preset.DefaultItems[0].Quantity = 0; break;
            case "capacity": preset.MaxItems = 2; break;
            case "budget": db.Products.Single(x => x.Id == 1).Price = 6000; break;
            case "allowed": preset.AllowedProductIds = [1]; break;
            case "stock": db.Products.Single(x => x.Id == 1).StockQuantity = 1; break;
            case "inactive": db.Products.Single(x => x.Id == 1).IsActive = false; break;
            case "variant": db.Products.Single(x => x.Id == 1).HasVariants = true; break;
            case "expired": db.Products.Single(x => x.Id == 1).ExpiresAt = DateTime.UtcNow.AddDays(-1); break;
        }
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveTemplateAsync(null, preset));
        Assert.Empty(db.GiftBoxTemplates);
    }

    [Fact]
    public async Task FixedBoxStillRechecksCurrentStockAndBudget()
    {
        using var db = await Database();
        var service = new GiftBoxService(db);
        var template = await service.SaveTemplateAsync(null, Preset(false));
        db.Products.Single(x => x.Id == 1).StockQuantity = 1;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveAsync("1", null, Selection(template.Id)));
        db.Products.Single(x => x.Id == 1).StockQuantity = 10;
        db.Products.Single(x => x.Id == 1).Price = 6000;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveAsync("1", null, Selection(template.Id)));
    }
}
