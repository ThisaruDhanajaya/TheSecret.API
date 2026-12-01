using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Reviews;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/reviews")]
public sealed class AdminReviewsController(IReviewService reviewService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken, [FromQuery] bool? isApproved = null,
        [FromQuery, Range(0, int.MaxValue)] int skip = 0, [FromQuery, Range(1, 100)] int take = 20, [FromQuery, RegularExpression("^(Pending|Approved|Rejected)$")] string? status = null) =>
        Ok(await reviewService.GetAllAsync(isApproved, skip, take, cancellationToken, status));

    [HttpPatch("{id:int:min(1)}/status")]
    public async Task<IActionResult> SetStatus(int id, ReviewStatusRequest request, CancellationToken cancellationToken) =>
        await reviewService.UpdateStatusAsync(id, request.Status) ? NoContent() : NotFound();
}
