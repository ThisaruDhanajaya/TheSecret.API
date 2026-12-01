using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Returns;
using TheSecret.Services.Implementations;

namespace TheSecret.API.Controllers;

[ApiController, Authorize(Roles = "Customer"), Route("api/returns")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CustomerReturnsController(CustomerAccountService accounts) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery, Range(1, int.MaxValue)] int? beforeId, [FromQuery, Range(1, 100)] int limit = 20, CancellationToken cancellationToken = default)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        return Ok(await accounts.ReturnsAsync(userId, beforeId, limit, cancellationToken));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        var record = await accounts.ReturnAsync(userId, id, cancellationToken);
        return record is null ? NotFound() : Ok(record);
    }

    [HttpPost]
    public IActionResult Create(CreateCustomerReturnRequest request, CancellationToken cancellationToken)
    {
        // Keep historical reads, but do not allow the old order-only flow to
        // bypass item policies, delivery deadlines or quantity checks.
        return Problem(statusCode: 410, title: "Please submit an item-level return request using /api/product-returns.");
    }
}
