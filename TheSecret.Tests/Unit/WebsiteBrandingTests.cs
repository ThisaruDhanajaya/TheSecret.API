using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using Xunit;

namespace TheSecret.Tests.Unit;

public sealed class WebsiteBrandingTests
{
    [Fact]
    public async Task SavedBrandingIsPublicAndPreservesOperationalSettings()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ApplicationDbContext(options);
        db.StoreSettings.Add(new StoreSetting { Id = 1, City = "Kandy", BaseDeliveryFee = 450,
            IsStoreOpen = false, IsDeliveryEnabled = false, IsPickupEnabled = true,
            OpeningTime = new TimeOnly(10, 30), ContactEmail = "store@example.com" });
        await db.SaveChangesAsync();
        var controller = new WebsiteBrandingController(db);
        var request = new WebsiteBrandingRequest { WebsiteName = " New Shop ", Hotline = "+94 77 123 4567",
            WebsiteUrl = "https://shop.example.com", LogoUrl = "/api/media/images/logo.webp",
            PrimaryColor = "#114477", AccentColor = "#aa5500" };
        Assert.IsType<OkObjectResult>(await controller.Save(request, default));
        db.ChangeTracker.Clear();
        var response = Assert.IsType<WebsiteBrandingRequest>(Assert.IsType<OkObjectResult>(await controller.Get(default)).Value);
        Assert.Equal("New Shop", response.WebsiteName);
        Assert.Equal(request.Hotline, response.Hotline);
        Assert.Equal(request.LogoUrl, response.LogoUrl);
        Assert.Equal(request.WebsiteUrl, response.WebsiteUrl);
        Assert.Equal(request.PrimaryColor, response.PrimaryColor);
        Assert.Equal(request.AccentColor, response.AccentColor);
        var store = await db.StoreSettings.SingleAsync();
        Assert.Equal("Kandy", store.City);
        Assert.Equal(450, store.BaseDeliveryFee);
        Assert.False(store.IsStoreOpen);
        Assert.False(store.IsDeliveryEnabled);
        Assert.True(store.IsPickupEnabled);
        Assert.Equal(new TimeOnly(10, 30), store.OpeningTime);
        Assert.Equal("store@example.com", store.ContactEmail);
        Assert.True(Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), true));
    }

    [Theory]
    [InlineData("javascript:alert(1)", "")]
    [InlineData("https://shop.example", "data:image/svg+xml,test")]
    [InlineData("https://user:password@shop.example", "")]
    [InlineData("", "//other.example/logo.png")]
    public void RejectsUnsafeLinks(string website, string logo)
    {
        var request = new WebsiteBrandingRequest { WebsiteUrl = website, LogoUrl = logo };
        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), true));
    }

    [Fact]
    public void WritesRequireAdminAndPublicReadsAllowAnonymous()
    {
        var save = typeof(WebsiteBrandingController).GetMethod(nameof(WebsiteBrandingController.Save))!;
        var authorization = Assert.Single(save.GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>());
        Assert.Equal("Admin", authorization.Roles);
        var get = typeof(WebsiteBrandingController).GetMethod(nameof(WebsiteBrandingController.Get))!;
        Assert.Single(get.GetCustomAttributes(typeof(AllowAnonymousAttribute), false));
    }
}
