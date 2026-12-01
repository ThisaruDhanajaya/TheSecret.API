
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Support;
using TheSecret.Models.Entities;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/support/faqs")]
public sealed class SupportFaqController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public SupportFaqController(ApplicationDbContext db)
    {
        _db = db;
    }

    // Public: Published FAQs
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetPublished([FromQuery] string? category)
    {
        var faqs = await _db.SupportFaqs
            .AsNoTracking()
            .Where(x => x.IsPublished && (category == null || x.Category == category))
            .OrderBy(x => x.DisplayOrder)
            .ThenBy(x => x.Id)
            .ToListAsync();

        return Ok(faqs);
    }

    // Admin: All FAQs
    [HttpGet("admin")]
    [Authorize(Policy = "support.edit")]
    public async Task<IActionResult> GetAll()
    {
        return Ok(await _db.SupportFaqs
            .AsNoTracking()
            .OrderBy(x => x.DisplayOrder)
            .ToListAsync());
    }

    // Admin: Create
    [HttpPost]
    [Authorize(Policy = "support.edit")]
    public async Task<IActionResult> Create(
        [FromBody] SaveFaqRequest request)
    {
        var faq = new SupportFaq
        {
            Category = request.Category.Trim(),
            Question = request.Question.Trim(),
            Answer = request.Answer.Trim(),
            IsPublished = request.IsPublished,
            DisplayOrder = request.DisplayOrder
        };

        _db.SupportFaqs.Add(faq);
        await _db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetAll),
            new { },
            faq);
    }

    // Admin: Update
    [HttpPut("{id:int}")]
    [Authorize(Policy = "support.edit")]
    public async Task<IActionResult> Update(
        int id, [FromBody] SaveFaqRequest request)
    {
        var faq = await _db.SupportFaqs.FindAsync(id);

        if (faq == null)
            return NotFound();

        faq.Category = request.Category.Trim();
        faq.Question = request.Question.Trim();
        faq.Answer = request.Answer.Trim();
        faq.IsPublished = request.IsPublished;
        faq.DisplayOrder = request.DisplayOrder;
        faq.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return Ok(faq);
    }

    // Admin: Soft delete (unpublish)
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "support.edit")]
    public async Task<IActionResult> Delete(int id)
    {
        var faq = await _db.SupportFaqs.FindAsync(id);

        if (faq == null)
            return NotFound();

        faq.IsPublished = false;
        faq.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return NoContent();
    }
}
