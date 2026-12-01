
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/brand-stories")]
public class BrandStoriesController : ControllerBase
{
    private readonly IBrandStoryService _service;

    public BrandStoriesController(IBrandStoryService service)
        => _service = service;

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => Ok(await _service.GetAllAsync(false, ct));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(
        int id, CancellationToken ct)
    {
        var story = await _service.GetByIdAsync(id, false, ct);
        return story == null ? NotFound() : Ok(story);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] BrandStoryRequest request,
        CancellationToken ct)
        => Ok(await _service.CreateAsync(request, ct));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id, [FromBody] BrandStoryRequest request,
        CancellationToken ct)
        => await _service.UpdateAsync(id, request, ct)
            ? NoContent() : NotFound();

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(
        int id, CancellationToken ct)
        => await _service.DeleteAsync(id, ct)
            ? NoContent() : NotFound();

    [HttpPost("{storyId:int}/slides")]
    public async Task<IActionResult> AddSlide(
        int storyId, [FromBody] BrandStorySlideRequest request,
        CancellationToken ct)
    {
        var slide = await _service.AddSlideAsync(
            storyId, request, ct);

        return slide == null ? NotFound() : Ok(slide);
    }

    [HttpPut("slides/{id:int}")]
    public async Task<IActionResult> UpdateSlide(
        int id, [FromBody] BrandStorySlideRequest request,
        CancellationToken ct)
        => await _service.UpdateSlideAsync(id, request, ct)
            ? NoContent() : NotFound();

    [HttpDelete("slides/{id:int}")]
    public async Task<IActionResult> DeleteSlide(
        int id, CancellationToken ct)
        => await _service.DeleteSlideAsync(id, ct)
            ? NoContent() : NotFound();
}
