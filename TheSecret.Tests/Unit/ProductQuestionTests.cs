using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using Xunit;
namespace TheSecret.Tests;
public sealed class ProductQuestionTests
{
    private static ApplicationDbContext Database()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Users.AddRange(new User {Id=1,FullName="Admin",Email="admin@example.test",Role="Admin"}, new User {Id=2,FullName="Customer",Email="customer@example.test",PhoneNumber="0771234567",Role="Customer"}, new User {Id=3,FullName="Other",Email="other@example.test",Role="Customer"}, new User {Id=4,FullName="Inactive",Email="inactive@example.test",Role="Customer",IsActive=false});
        db.Products.AddRange(new Product {Id=7,Name="Cake",Price=100,SKU="CAKE",StockQuantity=5},new Product {Id=8,Name="Gift",Price=200},new Product {Id=9,Name="Hidden",IsActive=false}); db.SaveChanges(); return db;
    }
    private static ProductQuestionsController Controller(ApplicationDbContext db,int id) => new(db) {ControllerContext=new ControllerContext {HttpContext=new DefaultHttpContext {User=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,id.ToString())},"test"))}}};
    private static List<ProductQuestionsController.PublicQuestion> Questions(IActionResult result) => Assert.IsType<List<ProductQuestionsController.PublicQuestion>>(Assert.IsType<OkObjectResult>(result).Value);
    [Fact]
    public async Task CustomerAsksAdminAnswersAndPublishedAnswerAppearsOnlyOnTheCorrectProduct()
    {
        using var db=Database(); var customer=Controller(db,2); var admin=Controller(db,1);
        var asked=Assert.IsType<ProductQuestionsController.PublicQuestion>(Assert.IsType<OkObjectResult>(await customer.Ask(7,new(){Question=" Can I choose vanilla? "})).Value);
        Assert.Equal("Can I choose vanilla?",asked.Question); Assert.Null(asked.Answer);
        Assert.Empty(Questions(await customer.Published(7)));
        var inbox=Assert.IsType<List<ProductQuestionsController.InboxQuestion>>(Assert.IsType<OkObjectResult>(await admin.Inbox(7)).Value);
        Assert.Single(inbox); Assert.Equal("customer@example.test",inbox[0].Customer.Email); Assert.Equal("Cake",inbox[0].Product.Name);
        await admin.Answer(asked.Id,new(){Answer=" Yes, choose vanilla at checkout. ",IsPublished=true});
        var published=Assert.Single(Questions(await customer.Published(7))); Assert.Equal("Yes, choose vanilla at checkout.",published.Answer);
        Assert.Empty(Questions(await customer.Published(8))); Assert.Single(Questions(await customer.Mine(7)));
        var json=JsonSerializer.Serialize(published); Assert.DoesNotContain("customer@example.test",json); Assert.DoesNotContain("0771234567",json); Assert.DoesNotContain("CustomerId",json);
        var saved=await db.ProductQuestions.SingleAsync(); Assert.Equal(2,saved.CustomerId); Assert.Equal(1,saved.AnsweredById);
    }
    [Fact]
    public async Task PrivateAnswersRemainVisibleOnlyToTheirOwner()
    {
        using var db=Database();var customer=Controller(db,2); var other=Controller(db,3);var admin=Controller(db,1);
        var asked=Assert.IsType<ProductQuestionsController.PublicQuestion>(Assert.IsType<OkObjectResult>(await customer.Ask(7,new(){Question="Custom request"})).Value);
        await admin.Answer(asked.Id,new(){Answer="Please discuss your request with us.",IsPublished=false});
        Assert.Empty(Questions(await other.Mine(7)));Assert.Empty(Questions(await other.Published(7)));
        Assert.NotNull(Assert.Single(Questions(await customer.Mine(7))).Answer);
    }
    [Theory]
    [InlineData(1)] [InlineData(4)] [InlineData(999)]
    public async Task OnlyActiveCustomersCanAskOrReadTheirOwnQuestions(int userId)
    {
        using var db=Database();var controller=Controller(db,userId);
        Assert.IsType<ForbidResult>(await controller.Ask(7,new(){Question="No"}));Assert.IsType<ForbidResult>(await controller.Mine(7));Assert.Empty(db.ProductQuestions);
    }
    [Fact]
    public async Task CustomersCannotAccessInboxOrAnswerQuestions()
    {
        using var db=Database();var controller=Controller(db,2);
        Assert.IsType<ForbidResult>(await controller.Inbox());Assert.IsType<ForbidResult>(await controller.Answer(1,new(){Answer="No"}));
        foreach(var method in new[]{nameof(ProductQuestionsController.Inbox),nameof(ProductQuestionsController.Answer)}) {
            var policy=Assert.Single(typeof(ProductQuestionsController).GetMethod(method)!.GetCustomAttributes(typeof(AuthorizeAttribute),true).Cast<AuthorizeAttribute>());Assert.Equal("Admin",policy.Roles);Assert.Equal("support.edit",policy.Policy);
        }
    }
    [Fact]
    public async Task InvalidQuestionsAndUnavailableProductsAreRejected()
    {
        using var db=Database();var controller=Controller(db,2);
        Assert.IsType<BadRequestObjectResult>(await controller.Ask(7,new(){Question="  "}));Assert.IsType<BadRequestObjectResult>(await controller.Ask(7,new(){Question=new string('q',1001)}));
        Assert.IsType<NotFoundResult>(await controller.Ask(9,new(){Question="Unavailable"}));Assert.IsType<NotFoundResult>(await controller.Ask(999,new(){Question="Missing"}));Assert.Empty(db.ProductQuestions);
    }
    [Fact]
    public async Task PublishingCanBeReversedAndAnswersCannotBeBlank()
    {
        using var db=Database();var customer=Controller(db,2);var admin=Controller(db,1);
        var asked=Assert.IsType<ProductQuestionsController.PublicQuestion>(Assert.IsType<OkObjectResult>(await customer.Ask(7,new(){Question="Question"})).Value);
        Assert.IsType<BadRequestObjectResult>(await admin.Answer(asked.Id,new(){Answer="  "}));
        await admin.Answer(asked.Id,new(){Answer="Answer",IsPublished=true});Assert.Single(Questions(await customer.Published(7)));
        await admin.Answer(asked.Id,new(){Answer="Private updated answer",IsPublished=false});Assert.Empty(Questions(await customer.Published(7)));
        Assert.Equal("Private updated answer",Assert.Single(Questions(await customer.Mine(7))).Answer);
    }
}
