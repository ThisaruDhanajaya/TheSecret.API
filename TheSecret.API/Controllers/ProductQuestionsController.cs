using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

namespace TheSecret.API.Controllers;
[ApiController, Route("api/support/product-questions")]
public sealed class ProductQuestionsController(ApplicationDbContext db) : ControllerBase
{
    private int CurrentId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    public sealed record PublicQuestion(int Id, int ProductId, string Question, string? Answer, DateTime CreatedAt, DateTime? AnsweredAt);
    private IQueryable<PublicQuestion> PublicRows(IQueryable<ProductQuestion> query) => query
        .OrderByDescending(q => q.Id).Take(100).Select(q => new PublicQuestion(q.Id, q.ProductId, q.Question, q.Answer, q.CreatedAt, q.AnsweredAt));

    [HttpGet("products/{productId:int}"), AllowAnonymous]
    public async Task<IActionResult> Published(int productId) => Ok(await PublicRows(db.ProductQuestions.AsNoTracking()
        .Where(q => q.ProductId == productId && q.Product.IsActive && q.IsPublished && q.Answer != null)).ToListAsync());

    [HttpGet("products/{productId:int}/mine"), Authorize(Roles = "Customer")]
    public async Task<IActionResult> Mine(int productId)
    {
        if (!await db.Users.AnyAsync(u => u.Id == CurrentId && u.IsActive && u.Role == "Customer")) return Forbid();
        return Ok(await PublicRows(db.ProductQuestions.AsNoTracking().Where(q => q.ProductId == productId && q.CustomerId == CurrentId)).ToListAsync());
    }
    public sealed class AskRequest { [Required, StringLength(1000, MinimumLength = 1)] public string Question { get; set; } = ""; }
    [HttpPost("products/{productId:int}"), Authorize(Roles = "Customer")]
    public async Task<IActionResult> Ask(int productId, AskRequest request)
    {
        if (!await db.Users.AnyAsync(u => u.Id == CurrentId && u.IsActive && u.Role == "Customer")) return Forbid();
        if (!await db.Products.AnyAsync(p => p.Id == productId && p.IsActive)) return NotFound();
        if (string.IsNullOrWhiteSpace(request.Question) || request.Question.Length > 1000) return BadRequest(new { message = "Enter a question of up to 1000 characters." });
        var question = new ProductQuestion { ProductId = productId, CustomerId = CurrentId, Question = request.Question.Trim() };
        db.ProductQuestions.Add(question); await db.SaveChangesAsync();
        return Ok(new PublicQuestion(question.Id, question.ProductId, question.Question, null, question.CreatedAt, null));
    }

    public sealed record CustomerDetails(int Id, string FullName, string Email, string? PhoneNumber);
    public sealed record ProductDetails(int Id, string Name, string? Description, string? Sku, decimal Price, int StockQuantity);
    public sealed record InboxQuestion(int Id, string Question, string? Answer, bool IsPublished, DateTime CreatedAt, DateTime? AnsweredAt, CustomerDetails Customer, ProductDetails Product);
    private IQueryable<InboxQuestion> InboxRows(IQueryable<ProductQuestion> query) => query.OrderByDescending(q => q.Id).Take(100)
        .Select(q => new InboxQuestion(q.Id, q.Question, q.Answer, q.IsPublished, q.CreatedAt, q.AnsweredAt,
            new CustomerDetails(q.Customer.Id, q.Customer.FullName, q.Customer.Email, q.Customer.PhoneNumber),
            new ProductDetails(q.Product.Id, q.Product.Name, q.Product.Description, q.Product.SKU, q.Product.Price, q.Product.StockQuantity)));

    [HttpGet("inbox"), Authorize(Roles = "Admin", Policy = "support.edit")]
    public async Task<IActionResult> Inbox([FromQuery] int? productId = null)
    {
        if (!await db.Users.AnyAsync(u => u.Id == CurrentId && u.IsActive && u.Role == "Admin")) return Forbid();
        return Ok(await InboxRows(db.ProductQuestions.AsNoTracking().Where(q => productId == null || q.ProductId == productId)).ToListAsync());
    }
    public sealed class AnswerRequest { [Required, StringLength(4000, MinimumLength = 1)] public string Answer { get; set; } = ""; public bool IsPublished { get; set; } = true; }
    [HttpPut("{questionId:int}/answer"), Authorize(Roles = "Admin", Policy = "support.edit")]
    public async Task<IActionResult> Answer(int questionId, AnswerRequest request)
    {
        if (!await db.Users.AnyAsync(u => u.Id == CurrentId && u.IsActive && u.Role == "Admin")) return Forbid();
        if (string.IsNullOrWhiteSpace(request.Answer) || request.Answer.Length > 4000) return BadRequest(new { message = "Enter an answer of up to 4000 characters." });
        var question = await db.ProductQuestions.FindAsync(questionId);
        if (question == null) return NotFound();
        question.Answer = request.Answer.Trim(); question.IsPublished = request.IsPublished; question.AnsweredAt = DateTime.UtcNow; question.AnsweredById = CurrentId;
        await db.SaveChangesAsync();
        return Ok(await InboxRows(db.ProductQuestions.AsNoTracking().Where(q => q.Id == questionId)).SingleAsync());
    }
}
