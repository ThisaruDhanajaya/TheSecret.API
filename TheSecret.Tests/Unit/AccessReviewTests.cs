using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TheSecret.API.Controllers.Admin;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Permissions;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace TheSecret.Tests;

public sealed class AccessReviewTests
{
    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);

    [Fact]
    public async Task PermissionControllerReturnsRoleObjectAndAuditUsesChangedFields()
    {
        using var db = Database();
        var service = new PermissionService(db);
        await service.ReplaceAsync("Vendor", ["products.view", "orders.view"], 7);
        var role = Assert.IsType<RolePermissionsResponse>(Assert.IsType<OkObjectResult>(await new PermissionsController(service).Get("Vendor")).Value);
        Assert.Equal("Vendor", role.RoleName);
        Assert.Equal(new[] { "orders.view", "products.view" }, role.Permissions);
        await service.ReplaceAsync("Vendor", ["orders.view"], 7);
        var audit = await service.GetAuditAsync();
        Assert.Equal(2, audit.Count);
        Assert.Equal("Vendor", audit[0].RoleName);
        Assert.Equal(7, audit[0].ChangedByUserId);
        Assert.NotEqual(default, audit[0].ChangedAt);
        Assert.Contains("products.view", audit[0].Details);
        Assert.Equal("ReplacePermissions", audit[0].Action);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Customer")]
    public async Task ProtectedRolesRemainReadOnly(string role)
    {
        using var db = Database();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PermissionService(db).ReplaceAsync(role, [], 7));
        Assert.Empty(db.PermissionAuditLogs);
    }

    [Fact]
    public async Task ReviewModerationReturnsNativeMetadataAndFiltersExactStatuses()
    {
        using var db = Database();
        db.Products.Add(new Product { Id = 10, Name = "Gift box" });
        db.ProductReviews.AddRange(
            new ProductReview { Id = 1, ProductId = 10, ReviewerName = "Alex", Rating = 5, Comment = "Lovely", Status = "Pending", IsVerifiedPurchase = true },
            new ProductReview { Id = 2, ProductId = 10, ReviewerName = "Sam", Rating = 4, Comment = "Nice", Status = "Rejected" });
        await db.SaveChangesAsync();
        var service = new ReviewService(db, null!);
        var pending = Assert.Single(await service.GetAllAsync(status: "Pending"));
        Assert.Equal("Alex", pending.ReviewerName); Assert.Equal("Gift box", pending.ProductName);
        Assert.Equal("Pending", pending.Status); Assert.True(pending.IsVerifiedPurchase);
        Assert.Equal(2, Assert.Single(await service.GetAllAsync(status: "Rejected")).Id);
        Assert.True(await service.UpdateStatusAsync(1, "Approved"));
        var approved = Assert.Single(await service.GetAllAsync(status: "Approved"));
        Assert.NotNull(approved.UpdatedAt);
        Assert.True((await db.ProductReviews.FindAsync(1))!.IsApproved);
        Assert.Single(await service.GetProductReviewsAsync(10));
        Assert.True(await service.UpdateStatusAsync(1, "Rejected"));
        Assert.Empty(await service.GetProductReviewsAsync(10));
        Assert.False((await db.ProductReviews.FindAsync(1))!.IsApproved);
        Assert.False(await service.UpdateStatusAsync(1, "Invalid"));
        Assert.False(await service.UpdateStatusAsync(999, "Approved"));
    }

    [Fact]
    public async Task ReviewPagesAreStableAndInvalidFiltersDoNotReturnAllReviews()
    {
        using var db = Database();
        for (var id = 1; id <= 25; id++) db.ProductReviews.Add(new ProductReview { Id = id, CreatedAt = new DateTime(2026, 11, 15), Comment = "Review", Rating = 4 });
        await db.SaveChangesAsync();
        var service = new ReviewService(db, null!);
        var first = await service.GetAllAsync(take: 20);
        var next = await service.GetAllAsync(skip: 20, take: 20);
        Assert.Equal(20, first.Count); Assert.Equal(5, next.Count);
        Assert.Empty(first.Select(r => r.Id).Intersect(next.Select(r => r.Id)));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAllAsync(status: "Invalid"));
    }
}
