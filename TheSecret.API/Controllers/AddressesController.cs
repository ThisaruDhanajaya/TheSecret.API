
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Addresses;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/addresses")]
[Authorize]
public class AddressesController(IAddressService addressService) : ControllerBase
{
    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> GetAddresses()
    {
        return Ok(await addressService.GetAllAsync(CurrentUserId));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetAddress(int id)
    {
        var address = await addressService.GetByIdAsync(id, CurrentUserId);
        return address is null ? NotFound() : Ok(address);
    }

    [HttpPost]
    public async Task<IActionResult> AddAddress(
        [FromBody] AddressRequest request)
    {
        var address = await addressService.CreateAsync(CurrentUserId, request);
        return CreatedAtAction(nameof(GetAddress), new { id = address.Id }, address);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateAddress(int id, AddressRequest request)
    {
        return await addressService.UpdateAsync(id, CurrentUserId, request) ? NoContent() : NotFound();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteAddress(int id)
    {
        return await addressService.DeleteAsync(id, CurrentUserId) ? NoContent() : NotFound();
    }
}
