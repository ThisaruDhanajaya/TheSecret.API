
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Vendors;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers.Admin;

[ApiController]
[Route("api/admin/vendors")]
[Authorize(Policy = "vendors.edit")]
public class VendorsController : ControllerBase
{
    private readonly IVendorService _vendors;

    public VendorsController(IVendorService vendors)
    {
        _vendors = vendors;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        return Ok(await _vendors.GetAllAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var vendor = await _vendors.GetByIdAsync(id);
        return vendor is null ? NotFound() : Ok(vendor);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateVendorRequest request)
    {
        var vendor = await _vendors.CreateAsync(request);

        return CreatedAtAction(
            nameof(GetById),
            new { id = vendor.Id },
            vendor);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id, [FromBody] UpdateVendorRequest request)
    {
        return await _vendors.UpdateAsync(id, request)
            ? NoContent()
            : NotFound();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Deactivate(int id)
    {
        return await _vendors.DeactivateAsync(id)
            ? NoContent()
            : NotFound();
    }

    [HttpGet("{id:int}/assignments")]
    public async Task<IActionResult> Assignments(int id) => Ok(await _vendors.GetAssignmentsAsync(id));
    [HttpPut("{id:int}/products")]
    public async Task<IActionResult> AssignProduct(int id, AssignVendorProductRequest request) { await _vendors.AssignProductAsync(id, request); return NoContent(); }
    [HttpDelete("{id:int}/products/{productId:int}")]
    public async Task<IActionResult> RemoveProduct(int id, int productId) { await _vendors.RemoveProductAsync(id, productId); return NoContent(); }
    [HttpPut("{id:int}/branches/{branchId:int}")]
    public async Task<IActionResult> AssignBranch(int id, int branchId) { await _vendors.AssignBranchAsync(id, branchId); return NoContent(); }
    [HttpDelete("{id:int}/branches/{branchId:int}")]
    public async Task<IActionResult> RemoveBranch(int id, int branchId) { await _vendors.RemoveBranchAsync(id, branchId); return NoContent(); }

    [HttpPut("{id:int}/users/{userId:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> GrantUserAccess(int id, int userId) { await _vendors.SetUserAccessAsync(id, userId, true); return NoContent(); }
    [HttpDelete("{id:int}/users/{userId:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> RevokeUserAccess(int id, int userId) { await _vendors.SetUserAccessAsync(id, userId, false); return NoContent(); }
}
