using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Options;
using TheSecret.API.Authorization;
using TheSecret.Data.Context;
using TheSecret.Models.Configuration;
using TheSecret.Models.DTOs.Calendar;
using TheSecret.Models.DTOs.Email;
using TheSecret.Models.DTOs.Support;
using TheSecret.Models.DTOs.Tasks;
using TheSecret.Models.DTOs.Vendors;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using TheSecret.Utility.Responses;
using Xunit;
namespace TheSecret.Tests;
public sealed class ManagementModuleTests
{
    private static ApplicationDbContext CreateDb()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
        db.Users.AddRange(new User { Id = 1, Role = "Admin" }, new User { Id = 2, Role = "Customer" }, new User { Id = 3, Role = "Customer" }, new User { Id = 4, Role = "Vendor" });
        db.SaveChanges(); return db;
    }
    [Fact]
    public async Task RoleGrantChangesAreImmediateAndAudited()
    {
        using var db = CreateDb(); var service = new PermissionService(db);
        Assert.True(await service.HasPermissionAsync("Admin", "tasks.edit"));
        Assert.False(await service.HasPermissionAsync("Staff", "tasks.edit"));
        await service.ReplaceAsync("Staff", new[] { "tasks.edit" }, 1);
        Assert.True(await service.HasPermissionAsync("Staff", "tasks.edit"));
        await service.ReplaceAsync("Staff", Array.Empty<string>(), 1);
        Assert.False(await service.HasPermissionAsync("Staff", "tasks.edit"));
        Assert.Equal(2, (await service.GetAuditAsync()).Count);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ReplaceAsync("Admin", Array.Empty<string>(), 1));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ReplaceAsync("Staff", new[] { "permissions.edit" }, 1));
    }
    [Fact]
    public async Task AuthorizationHandlerEnforcesRoleGrants()
    {
        using var db = CreateDb(); var service = new PermissionService(db); var handler = new PermissionAuthorizationHandler(service);
        var requirement = new PermissionRequirement("vendors.edit");
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "Vendor") }, "test"));
        var denied = new AuthorizationHandlerContext(new[] { requirement }, user, null); await handler.HandleAsync(denied); Assert.False(denied.HasSucceeded);
        await service.ReplaceAsync("Vendor", new[] { "vendors.edit" }, 1);
        var allowed = new AuthorizationHandlerContext(new[] { requirement }, user, null); await handler.HandleAsync(allowed); Assert.True(allowed.HasSucceeded);
    }
    [Fact]
    public async Task ChatEnforcesOwnershipAndPermissionRevocation()
    {
        using var db = CreateDb(); var permissions = new PermissionService(db); var chat = new ChatService(db, permissions);
        var saved = await chat.SendAsync(2, 2, "Customer", " hello "); Assert.Equal("hello", saved.Message);
        await chat.SendAsync(2, 1, "Admin", "reply");
        Assert.Equal(2, (await chat.HistoryAsync(2, 2, "Customer")).Count);
        Assert.Single(await chat.HistoryAsync(2, 2, "Customer", saved.Id));
        Assert.Single(await chat.InboxAsync(1, "Admin"));
        Assert.Equal(404, (await Assert.ThrowsAsync<ApiException>(() => chat.HistoryAsync(2, 3, "Customer"))).StatusCode);
        await Assert.ThrowsAsync<ApiException>(() => chat.SendAsync(2, 4, "Vendor", "bad"));
        await Assert.ThrowsAsync<ApiException>(() => chat.SendAsync(2, 2, "Customer", " "));
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiException>(() => chat.InboxAsync(4, "Vendor"))).StatusCode);
    }
    [Fact]
    public async Task TasksValidateDatesAndSupportCrud()
    {
        using var db = CreateDb(); var service = new TodoTaskService(db);
        var request = new SaveTodoTaskRequest { Title = " follow up ", AssignedToUserId = 1, Priority = "High", Status = "Pending", DueAt = DateTime.UtcNow.AddDays(1) };
        var task = await service.CreateAsync(request, 1); Assert.Equal("follow up", task.Title);
        Assert.Single((await service.GetAllAsync(1, 20, null, "Pending", null, 1)).Items);
        request.Status = "Completed"; Assert.True(await service.UpdateAsync(task.Id, request));
        Assert.Empty((await service.GetAllAsync(1, 20, null, "Pending", null, 1)).Items);
        request.AssignedToUserId = 99; await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(request, 1));
        request.AssignedToUserId = null; request.DueAt = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(request, 1));
        Assert.True(await service.DeleteAsync(task.Id)); Assert.Null(await service.GetByIdAsync(task.Id));
    }
    [Fact]
    public async Task VendorAssignmentsValidateReferencesAndReactivateWithoutDuplicates()
    {
        using var db = CreateDb(); db.Vendors.Add(new Vendor { Id = 1 }); db.Products.Add(new Product { Id = 10 }); db.Branches.Add(new Branch { Id = 20 }); await db.SaveChangesAsync();
        var service = new VendorService(db); var request = new AssignVendorProductRequest { ProductId = 10, PurchasePrice = 10 };
        await service.AssignProductAsync(1, request); await service.RemoveProductAsync(1, 10); await service.AssignProductAsync(1, request);
        Assert.True(Assert.Single(db.VendorProducts).IsAvailable);
        await service.AssignBranchAsync(1, 20); await service.RemoveBranchAsync(1, 20); await service.AssignBranchAsync(1, 20); Assert.True(Assert.Single(db.VendorBranches).IsActive);
        await service.SetUserAccessAsync(1, 4, true); Assert.True(Assert.Single(db.VendorUserAccesses).IsActive);
        await service.SetUserAccessAsync(1, 4, false); Assert.False(Assert.Single(db.VendorUserAccesses).IsActive);
        await Assert.ThrowsAsync<ApiException>(() => service.SetUserAccessAsync(1, 2, true));
        request.ProductId = 99; await Assert.ThrowsAsync<ApiException>(() => service.AssignProductAsync(1, request));
    }
    [Fact]
    public async Task QuestionsProtectPrivateRepliesAndCustomerOrders()
    {
        using var db = CreateDb(); db.Orders.Add(new Order { Id = 10, UserId = 2 }); db.OrderItems.Add(new OrderItem { Id = 11, OrderId = 10, ProductId = 12 });
        db.Vendors.Add(new Vendor { Id = 20 }); db.VendorProducts.Add(new VendorProduct { VendorId = 20, ProductId = 12 }); db.VendorUserAccesses.Add(new VendorUserAccess { VendorId = 20, UserId = 4, IsActive = true }); await db.SaveChangesAsync();
        var service = new OrderQuestionService(db, new PermissionService(db));
        var question = await service.CreateAsync(10, 2, new CreateOrderQuestionRequest { Question = "When?", OrderItemId = 11 });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateAsync(10, 3, new CreateOrderQuestionRequest { Question = "wrong" }));
        await service.AssignVendorAsync(question.Id, 20);
        await service.ReplyAsync(question.Id, 1, "Admin", new CreateQuestionReplyRequest { Message = "Private admin note", IsInternal = true });
        await service.ReplyAsync(question.Id, 4, "Vendor", new CreateQuestionReplyRequest { Message = "Vendor note" });
        await service.ReplyAsync(question.Id, 1, "Admin", new CreateQuestionReplyRequest { Message = "Public answer" });
        Assert.Single((await service.GetForOrderAsync(10, 2, "Customer")).Single().Replies);
        Assert.Equal(2, (await service.GetInboxAsync(4, "Vendor")).Single().Replies.Count);
        Assert.Equal(3, (await service.GetInboxAsync(1, "Admin")).Single().Replies.Count);
        await service.UpdateStatusAsync(question.Id, "Closed");
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ReplyAsync(question.Id, 2, "Customer", new CreateQuestionReplyRequest { Message = "later" }));
    }
    [Fact]
    public async Task CalendarRejectsInvalidRangesAndFindsOverlappingEvents()
    {
        using var db = CreateDb(); var service = new CalendarService(db); var start = DateTime.UtcNow;
        var request = new CalendarEventRequest { Title = "Meeting", StartAt = start, EndAt = start.AddHours(2) };
        var item = await service.CreateAsync(request, 1);
        Assert.Single(await service.GetAllAsync(start.AddHours(1), start.AddHours(3), null, null));
        Assert.Empty(await service.GetAllAsync(start.AddHours(2), start.AddHours(3), null, null));
        request.EndAt = start; await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(item.Id, request));
        request.EndAt = start.AddHours(2); request.VendorId = 99; await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(request, 1));
    }
    [Fact]
    public async Task InvalidSmtpConfigurationPersistsFailureWithoutLeakingSecrets()
    {
        using var db = CreateDb(); var service = new EmailService(db, Options.Create(new EmailSettings { Host = "", Password = "secret" }));
        var result = await service.SendAsync(new SendEmailRequest { To = "test@example.com", Subject = "test", Body = "test" });
        Assert.Equal("Failed", result.Status); Assert.DoesNotContain("secret", result.ErrorMessage!);
        Assert.Single(await service.GetHistoryAsync());
    }
    [Fact]
    public void NewMigrationIsAdditiveAndHasNoPendingModelChanges()
    {
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=unused;Database=Test;Integrated Security=true;TrustServerCertificate=true").Options);
        Assert.False(db.Database.HasPendingModelChanges());
        var sql = db.GetService<IMigrator>().GenerateScript("20261113152849_AddBranchDistrict");
        foreach (var table in new[] { "EmailLogs", "Vendors", "VendorProducts", "VendorBranches", "ChatMessages", "OrderQuestions", "SupportFaqs", "CalendarEvents", "TodoTasks", "RolePermissions", "PermissionAuditLogs" }) Assert.Contains($"CREATE TABLE [{table}]", sql);
        Assert.DoesNotContain("DROP TABLE", sql);
    }
}
