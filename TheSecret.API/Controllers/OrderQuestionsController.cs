
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Support;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Authorize]
[Route("api/support")]
public sealed class OrderQuestionsController : ControllerBase
{
    private readonly IOrderQuestionService _service;

    public OrderQuestionsController(IOrderQuestionService service)
    {
        _service = service;
    }

    private int CurrentUserId =>
        int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var id)
            ? id
            : throw new UnauthorizedAccessException();

    private string CurrentRole =>
        User.FindFirstValue(ClaimTypes.Role)
        ?? User.FindFirstValue("role")
        ?? "";

    [HttpPost("orders/{orderId:int}/questions")]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Create(
        int orderId,
        [FromBody] CreateOrderQuestionRequest request)
    {
        try
        {
            var result = await _service.CreateAsync(
                orderId, CurrentUserId, request);

            return Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("orders/{orderId:int}/questions")]
    [Authorize(Roles = "Admin,Customer,Vendor")]
    public async Task<IActionResult> GetOrderQuestions(
        int orderId)
    {
        try
        {
            var result = await _service.GetForOrderAsync(
                orderId, CurrentUserId, CurrentRole);

            return Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound();
        }
    }

    [HttpGet("inbox")]
    [Authorize(Roles = "Admin,Vendor")]
    public async Task<IActionResult> Inbox()
    {
        return Ok(await _service.GetInboxAsync(
            CurrentUserId, CurrentRole));
    }

    [HttpPost("questions/{questionId:int}/replies")]
    [Authorize(Roles = "Admin,Customer,Vendor")]
    public async Task<IActionResult> Reply(
        int questionId,
        [FromBody] CreateQuestionReplyRequest request)
    {
        try
        {
            var result = await _service.ReplyAsync(
                questionId,
                CurrentUserId,
                CurrentRole,
                request);

            return Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPatch("questions/{questionId:int}/assign-vendor")]
    [Authorize(Roles = "Admin", Policy = "support.edit")]
    public async Task<IActionResult> AssignVendor(
        int questionId,
        [FromBody] AssignVendorRequest request)
    {
        try
        {
            await _service.AssignVendorAsync(
                questionId, request.VendorId);

            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPatch("questions/{questionId:int}/status")]
    [Authorize(Roles = "Admin", Policy = "support.edit")]
    public async Task<IActionResult> UpdateStatus(
        int questionId,
        [FromBody] UpdateQuestionStatusRequest request)
    {
        try
        {
            await _service.UpdateStatusAsync(
                questionId, request.Status);

            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
