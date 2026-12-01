using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Reviews;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using TheSecret.Utility.Responses;
using Xunit;

namespace TheSecret.Tests;
public sealed class CustomerPurchaseReviewTests
{
    private static ApplicationDbContext Database()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Users.AddRange(new User { Id = 1, FullName = "Real Buyer", Role = "Customer" }, new User { Id = 2, FullName = "Other Buyer", Role = "Customer" }, new User { Id = 3, Role = "Admin" });
        db.Orders.AddRange(new Order { Id = 14, UserId = 1, Status = "Delivered", Items = [new OrderItem { ProductId = 10, ProductName = "Gift", Quantity = 1 }] },
            new Order { Id = 15, UserId = 1, Status = "Preparing", Items = [new OrderItem { ProductId = 10, Quantity = 1 }] });
        db.SaveChanges(); return db;
    }
    private static ReviewRequest Request(int orderId = 14) => new() { OrderId = orderId, Rating = 5, Comment = " Lovely gift " };
    [Fact]
    public async Task OnlyDeliveredProductBuyerCanCreateAndOnlyOnce()
    {
        using var db = Database(); var service = new ReviewService(db, null!);
        Assert.Null(await service.CreateAsync(10, 2, Request()));
        Assert.Null(await service.CreateAsync(11, 1, Request()));
        Assert.Null(await service.CreateAsync(10, 1, Request(15)));
        Assert.Null(await service.CreateAsync(10, 3, Request()));
        var created = await service.CreateAsync(10, 1, Request());
        Assert.NotNull(created); Assert.Equal("Real Buyer", created.ReviewerName);
        Assert.Equal("Lovely gift", created.Comment); Assert.Equal("Pending", created.Status); Assert.True(created.IsVerifiedPurchase);
        Assert.Null(await service.CreateAsync(10, 1, Request())); Assert.Single(db.ProductReviews);
        Assert.Empty(await service.GetProductReviewsAsync(10));
    }
    [Fact]
    public async Task OnlyOriginalBuyerCanEditAndEditedReviewsRequireApprovalAgain()
    {
        using var db = Database(); var service = new ReviewService(db, null!);
        var review = (await service.CreateAsync(10, 1, Request()))!;
        await service.UpdateStatusAsync(review.Id, "Approved");
        Assert.False(await service.UpdateAsync(review.Id, 2, Request()));
        Assert.False(await service.UpdateAsync(review.Id, 1, Request(15)));
        Assert.True(await service.UpdateAsync(review.Id, 1, new() { OrderId = 14, Rating = 4, Comment = "Edited feedback" }));
        var saved = await db.ProductReviews.SingleAsync();
        Assert.Equal("Pending", saved.Status); Assert.False(saved.IsApproved); Assert.NotNull(saved.UpdatedAt);
        Assert.Empty(await service.GetProductReviewsAsync(10));
    }
    [Fact]
    public async Task InvalidRatingAndBlankCommentsAreRejectedInTheService()
    {
        using var db = Database(); var service = new ReviewService(db, null!);
        await Assert.ThrowsAsync<ApiException>(() => service.CreateAsync(10, 1, new() { OrderId = 14, Rating = 6, Comment = "Hi" }));
        await Assert.ThrowsAsync<ApiException>(() => service.CreateAsync(10, 1, new() { OrderId = 14, Rating = 5, Comment = "  " }));
        Assert.Empty(db.ProductReviews);
    }
    [Fact]
    public async Task MineNeverReturnsAnotherBuyersOrderOrReviews()
    {
        using var db = Database(); var controller = new CustomerReviewAccessController(db)
        { ControllerContext = new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "2"), new Claim(ClaimTypes.Role, "Customer")], "test")) } } };
        Assert.IsType<NotFoundResult>(await controller.Mine(14, default));
        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "1"), new Claim(ClaimTypes.Role, "Customer")], "test"));
        Assert.IsType<OkObjectResult>(await controller.Mine(14, default));
    }
    [Fact]
    public async Task PublicPagesIncludeOnlyApprovedReviewsAndCalculateAllRatingCounts()
    {
        using var db = Database();
        for (var id = 1; id <= 25; id++) db.ProductReviews.Add(new ProductReview { Id = id, ProductId = 10, Rating = id <= 20 ? 5 : 4, Status = "Approved", Comment = "Feedback" });
        db.ProductReviews.Add(new ProductReview { Id = 26, ProductId = 10, Rating = 1, Status = "Pending", Comment = "Hidden" });
        db.ProductReviews.Add(new ProductReview { Id = 27, ProductId = 10, Rating = 1, Status = "Rejected", Comment = "Hidden" });
        await db.SaveChangesAsync(); var controller = new CustomerReviewAccessController(db);
        var response = Assert.IsType<OkObjectResult>(await controller.Page(10, 20, 10));
        var json = System.Text.Json.JsonSerializer.SerializeToElement(response.Value);
        Assert.Equal(25, json.GetProperty("totalCount").GetInt32());
        Assert.Equal(4.8, json.GetProperty("averageRating").GetDouble(), 5);
        Assert.Equal(5, json.GetProperty("items").GetArrayLength());
        Assert.DoesNotContain("Hidden", json.ToString());
        Assert.Equal(2, json.GetProperty("ratingCounts").GetArrayLength());
    }
}
