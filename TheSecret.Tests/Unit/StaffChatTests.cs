using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using Xunit;

namespace TheSecret.Tests;
public sealed class StaffChatTests
{
    private static ApplicationDbContext Database()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Users.AddRange(new User { Id = 1, FullName = "One", Email = "one@example.test", Role = "Admin" },
            new User { Id = 2, FullName = "Two", Email = "two@example.test", Role = "Admin" },
            new User { Id = 3, FullName = "Three", Email = "three@example.test", Role = "Vendor" },
            new User { Id = 4, FullName = "Customer", Email = "customer@example.test", Role = "Customer" },
            new User { Id = 5, FullName = "Inactive", Email = "inactive@example.test", Role = "Admin", IsActive = false });
        db.SaveChanges(); return db;
    }
    private static StaffChatController Controller(ApplicationDbContext db, int id = 1) => new(db) {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()) }, "test")) } }
    };
    [Fact]
    public async Task ThreadContainsOnlyMessagesBetweenCurrentUserAndChosenPeer()
    {
        using var db = Database();
        db.StaffMessages.AddRange(new StaffMessage { SenderId = 1, RecipientId = 2, Message = "Private one" }, new StaffMessage { SenderId = 2, RecipientId = 1, Message = "Private two" }, new StaffMessage { SenderId = 2, RecipientId = 3, Message = "Hidden" }, new StaffMessage { SenderId = 1, RecipientId = 3, Message = "Other thread" });
        await db.SaveChangesAsync();
        var result = Assert.IsType<OkObjectResult>(await Controller(db).History(2));
        var messages = Assert.IsType<List<StaffMessage>>(result.Value);
        Assert.Equal(new[] { "Private one", "Private two" }, messages.Select(m => m.Message));
        var next = Assert.IsType<OkObjectResult>(await Controller(db).History(2, messages[0].Id));
        Assert.Single(Assert.IsType<List<StaffMessage>>(next.Value));
    }
    [Theory]
    [InlineData(4)] [InlineData(5)] [InlineData(999)]
    public async Task CustomerInactiveAndMissingUsersCannotReadOrSend(int id)
    {
        using var db = Database(); var controller = Controller(db, id);
        Assert.IsType<ForbidResult>(await controller.Staff());
        Assert.IsType<ForbidResult>(await controller.History(2));
        Assert.IsType<ForbidResult>(await controller.Send(2, new() { Message = "No" }));
        Assert.Empty(db.StaffMessages);
    }
    [Theory]
    [InlineData(1)] [InlineData(4)] [InlineData(5)] [InlineData(999)]
    public async Task RejectsSelfCustomerInactiveAndMissingRecipients(int recipient)
    {
        using var db = Database(); var controller = Controller(db);
        Assert.IsType<NotFoundResult>(await controller.History(recipient));
        Assert.IsType<NotFoundResult>(await controller.Send(recipient, new() { Message = "No" }));
    }
    [Fact]
    public async Task PersistsTrimmedPrivateMessageUsingAuthenticatedSender()
    {
        using var db = Database(); var controller = Controller(db);
        Assert.IsType<BadRequestObjectResult>(await controller.Send(2, new() { Message = "  " }));
        var result = Assert.IsType<OkObjectResult>(await controller.Send(3, new() { Message = " Hello colleague " }));
        var message = Assert.IsType<StaffMessage>(result.Value);
        Assert.Equal(1, message.SenderId); Assert.Equal(3, message.RecipientId); Assert.Equal("Hello colleague", message.Message);
        Assert.Single(db.StaffMessages);
    }
    [Fact]
    public void StaffRoutesRequireStaffRoleAtHttpBoundary()
    {
        var policy = Assert.Single(typeof(StaffChatController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal("Admin,Vendor", policy.Roles);
    }
}
