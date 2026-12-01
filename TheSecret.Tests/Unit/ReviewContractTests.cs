using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Reviews;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using Xunit;

namespace TheSecret.Tests;

public sealed class ReviewContractTests
{
    [Fact]
    public async Task AdminReviewListPreservesLegacyFiltersArrayPayloadAndOptionalStatus()
    {
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Products.Add(new Product { Id = 10, Name = "Test product" });
        var now = new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc);
        db.ProductReviews.AddRange(new[] { "Pending", "Approved", "Rejected" }.Select((status, i) => new ProductReview
        {
            Id = i + 1, ProductId = 10, Status = status, Rating = 5, Comment = "Feedback", ReviewerName = "Buyer",
            CreatedAt = now.AddMinutes(i), IsVerifiedPurchase = true, Images = ["/api/media/images/test.png"]
        }));
        await db.SaveChangesAsync();
        var service = new ReviewService(db, null!);
        var controller = new AdminReviewsController(service);
        async Task<IReadOnlyList<ReviewResponse>> Rows(bool? approved = null, int skip = 0, int take = 20, string? status = null)
        {
            var response = Assert.IsType<OkObjectResult>(await controller.Get(default, approved, skip, take, status));
            return Assert.IsAssignableFrom<IReadOnlyList<ReviewResponse>>(response.Value);
        }
        Assert.Equal(new[] { 3, 2, 1 }, (await Rows()).Select(r => r.Id));
        Assert.Equal("Approved", Assert.Single(await Rows(true)).Status);
        Assert.Equal(new[] { "Rejected", "Pending" }, (await Rows(false)).Select(r => r.Status));
        foreach (var status in new[] { "Pending", "Approved", "Rejected" }) Assert.Equal(status, Assert.Single(await Rows(status: status)).Status);
        Assert.Empty(await Rows(true, status: "Rejected"));
        Assert.Equal(2, Assert.Single(await Rows(skip: 1, take: 1)).Id);
        var payload = JsonSerializer.SerializeToElement(await Rows(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(JsonValueKind.Array, payload.ValueKind);
        foreach (var property in new[] { "id", "productId", "rating", "comment", "isVerifiedPurchase", "createdAt", "productName", "reviewerName", "status", "updatedAt", "images" })
            Assert.True(payload[0].TryGetProperty(property, out _), $"Review field missing: {property}");
        Assert.Equal("Test product", payload[0].GetProperty("productName").GetString());
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAllAsync(status: "Unreviewed"));
    }
}
