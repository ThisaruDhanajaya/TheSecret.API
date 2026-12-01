using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Branches;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController, Route("api/branches")]
public sealed class BranchesController(IBranchService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get() => Ok(await service.GetAllAsync());
    [HttpGet("{branchId:int}/products")]
    public async Task<IActionResult> Products(int branchId) => Ok(await service.GetBranchProductsAsync(branchId));
    [HttpGet("/api/products/{productId:int}/branches")]
    public async Task<IActionResult> ProductBranches(int productId) => Ok(await service.GetProductBranchesAsync(productId));
    [Authorize, HttpGet("/api/checkout/branches")]
    public async Task<IActionResult> Eligible([FromQuery] int? productId, [FromQuery] bool pickup = false) =>
        Ok(await service.GetEligibleAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), productId, pickup));
}

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/branches")]
public sealed class AdminBranchesController(IBranchService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get() => Ok(await service.GetAllAsync(true));
    [HttpPost]
    public async Task<IActionResult> Create(BranchRequest request) => StatusCode(201, await service.SaveAsync(null, request));
    [HttpPut("{branchId:int}")]
    public async Task<IActionResult> Update(int branchId, BranchRequest request) => Ok(await service.SaveAsync(branchId, request));
    [HttpPost("{branchId:int}/backfill-legacy-products")]
    public async Task<IActionResult> Backfill(int branchId, LegacyBranchBackfillRequest request) =>
        Ok(new { MigratedProducts = await service.BackfillLegacyAsync(branchId, request) });
}

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/products/{productId:int}/branches")]
public sealed class AdminProductBranchesController(IBranchService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(int productId) => Ok(await service.GetProductBranchesAsync(productId, true));
    [HttpPut]
    public async Task<IActionResult> Replace(int productId, List<BranchProductRequest> request) =>
        Ok(await service.SetProductBranchesAsync(productId, request, true));
    [HttpPost]
    public async Task<IActionResult> Add(int productId, BranchProductRequest request) =>
        StatusCode(201, await service.SetProductBranchesAsync(productId, [request], false));
    [HttpPatch("{branchId:int}")]
    public async Task<IActionResult> Update(int productId, int branchId, UpdateBranchProductRequest request) =>
        Ok(await service.UpdateProductBranchAsync(productId, branchId, request));
    [HttpDelete("{branchId:int}")]
    public async Task<IActionResult> Remove(int productId, int branchId)
    {
        await service.RemoveProductBranchAsync(productId, branchId); return NoContent();
    }
}
