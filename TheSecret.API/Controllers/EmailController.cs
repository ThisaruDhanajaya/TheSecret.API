using TheSecret.Services.Interfaces;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Email;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/admin/emails")]
[Authorize]
public class EmailController : ControllerBase
{
    private readonly IEmailService _emailService;

    public EmailController(IEmailService emailService)
    {
        _emailService = emailService;
    }

    [HttpPost("send")]
    [Authorize(Policy = "emails.create")]
    public async Task<IActionResult> Send(
        [FromBody] SendEmailRequest request,
        CancellationToken ct)
    {
        var result = await _emailService.SendAsync(
            request, ct);

        if (result.Status == "Failed")
        {
            return StatusCode(502, new
            {
                result.Id,
                result.Status,
                Message = "Email sending failed."
            });
        }

        return Ok(new
        {
            result.Id,
            result.Status,
            Message = "Email accepted by SMTP server."
        });
    }

    [HttpGet("history")]
    [Authorize(Policy = "emails.view")]
    public async Task<IActionResult> History(
        CancellationToken ct)
    {
        var history = await _emailService.GetHistoryAsync(ct);
        return Ok(history);
    }
}
