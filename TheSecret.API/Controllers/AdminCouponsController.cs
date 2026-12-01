using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Coupons;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/coupons")]
public sealed class AdminCouponsController(ICouponService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Ok(await service.GetAllAsync(cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var coupon = await service.GetByIdAsync(id, cancellationToken);
        return coupon is null ? NotFound() : Ok(coupon);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CouponRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var coupon = await service.CreateAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = coupon.Id }, coupon);
        }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, CouponRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var coupon = await service.UpdateAsync(id, request, cancellationToken);
            return coupon is null ? NotFound() : Ok(coupon);
        }
        catch (InvalidOperationException exception) { return Conflict(new { message = exception.Message }); }
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, CouponStatusRequest request, CancellationToken cancellationToken) =>
        await service.SetActiveAsync(id, request.IsActive, cancellationToken) ? NoContent() : NotFound();
}
