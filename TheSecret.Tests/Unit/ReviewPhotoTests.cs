using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;
using TheSecret.Utility.Responses;
using Xunit;

namespace TheSecret.Tests;

public sealed class ReviewPhotoTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "review-photos-" + Guid.NewGuid().ToString("N"));
    private readonly ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    public ReviewPhotoTests()
    {
        db.Users.Add(new User { Id = 1, Role = "Customer", IsActive = true });
        db.Orders.Add(new Order { Id = 10, UserId = 1, Status = "Delivered", Items = [new OrderItem { ProductId = 5 }] });
        db.ProductReviews.Add(new ProductReview { Id = 7, UserId = 1, OrderId = 10, ProductId = 5, Status = "Approved", IsApproved = true });
        db.SaveChanges();
    }
    private ReviewPhotosController Controller(int owner = 1) => new(db, new EnvironmentStub(),
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Media:ImageDirectory"] = directory }).Build())
    { ControllerContext = new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, owner.ToString())], "test")) } } };
    private static IFormFile Photo() => new FormFile(new MemoryStream(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a2ioAAAAASUVORK5CYII=")), 0, 68, "files", "cake.png");
    [Fact]
    public async Task UploadPersistsPhotosAndRequiresModerationAgain()
    {
        Assert.IsType<OkObjectResult>(await Controller().Upload(7, [Photo()], default));
        var review = await db.ProductReviews.SingleAsync();
        Assert.Single(review.Images); Assert.StartsWith("/api/media/images/", review.Images[0]);
        Assert.Single(Directory.GetFiles(directory)); Assert.Equal("Pending", review.Status); Assert.False(review.IsApproved);
        var page = Assert.IsType<OkObjectResult>(await new CustomerReviewAccessController(db).Page(5));
        Assert.DoesNotContain(review.Images[0], System.Text.Json.JsonSerializer.Serialize(page.Value));
        review.Status = "Approved"; await db.SaveChangesAsync();
        page = Assert.IsType<OkObjectResult>(await new CustomerReviewAccessController(db).Page(5));
        Assert.Contains(review.Images[0], System.Text.Json.JsonSerializer.Serialize(page.Value));
    }
    [Fact]
    public async Task OtherCustomersCannotUploadToAReview()
    {
        Assert.IsType<NotFoundResult>(await Controller(2).Upload(7, [Photo()], default));
        Assert.False(Directory.Exists(directory));
    }
    [Fact]
    public async Task RejectsInvalidImagesAndMoreThanFivePhotos()
    {
        var file = new FormFile(new MemoryStream("plain text"u8.ToArray()), 0, 10, "files", "fake.png");
        await Assert.ThrowsAsync<ApiException>(() => Controller().Upload(7, [file], default));
        await Assert.ThrowsAsync<ApiException>(() => Controller().Upload(7, Enumerable.Range(0, 6).Select(_ => Photo()).ToList(), default));
        Assert.Empty((await db.ProductReviews.SingleAsync()).Images); Assert.False(Directory.Exists(directory));
    }
    public void Dispose() { db.Dispose(); if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    private sealed class EnvironmentStub : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Tests";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
