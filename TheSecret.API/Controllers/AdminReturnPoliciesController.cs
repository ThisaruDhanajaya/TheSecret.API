
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.API.DTOs.Returns;
using TheSecret.API.Services.Returns;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/admin/return-policies")]
[Authorize(Roles = "Admin")]
public class AdminReturnPoliciesController : ControllerBase
{
    private readonly ReturnPolicyService _service;

    public AdminReturnPoliciesController(
        ReturnPolicyService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        return Ok(await _service.GetAllAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _service.GetByIdAsync(id);
        return result == null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        SaveReturnPolicyDto request)
    {
        var result = await _service.SaveAsync(request);
        return Ok(result);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        SaveReturnPolicyDto request)
    {
        var existing = await _service.GetByIdAsync(id);

        if (existing == null)
            return NotFound();

        if (existing.Scope != request.Scope ||
            existing.TargetId != request.TargetId)
            return BadRequest(
                "Scope and target cannot be changed.");

        var result = await _service.SaveAsync(request);
        return Ok(result);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await _service.DeleteAsync(id);
        return NoContent();
    }
}
