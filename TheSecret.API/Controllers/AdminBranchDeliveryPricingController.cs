using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/branches/{branchId:int}/delivery-pricing")]
public sealed class AdminBranchDeliveryPricingController(IBranchDeliveryPricingService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetRules(int branchId) =>
        Ok(await service.GetRulesAsync(branchId));

    [HttpGet("{ruleId:int}")]
    public async Task<IActionResult> GetRule(int branchId, int ruleId)
    {
        var rule = await service.GetRuleByIdAsync(branchId, ruleId);
        return rule is null ? NotFound() : Ok(rule);
    }

    [HttpPost]
    public async Task<IActionResult> CreateRule(int branchId, [FromBody] BranchDeliveryRuleRequest request) =>
        StatusCode(201, await service.CreateRuleAsync(branchId, request));

    [HttpPut("{ruleId:int}")]
    public async Task<IActionResult> UpdateRule(int branchId, int ruleId, [FromBody] BranchDeliveryRuleRequest request) =>
        Ok(await service.UpdateRuleAsync(branchId, ruleId, request));

    [HttpPatch("{ruleId:int}/status")]
    public async Task<IActionResult> UpdateStatus(int branchId, int ruleId, [FromBody] UpdateRuleStatusRequest request) =>
        await service.UpdateRuleStatusAsync(branchId, ruleId, request.IsEnabled) ? NoContent() : NotFound();

    [HttpDelete("{ruleId:int}")]
    public async Task<IActionResult> DeleteRule(int branchId, int ruleId) =>
        await service.DeleteRuleAsync(branchId, ruleId) ? NoContent() : NotFound();

    [HttpPost("{ruleId:int}/zones")]
    public async Task<IActionResult> AddZone(int branchId, int ruleId, [FromBody] BranchDeliveryZoneRequest request) =>
        StatusCode(201, await service.AddZoneAsync(branchId, ruleId, request));

    [HttpDelete("{ruleId:int}/zones/{zoneId:int}")]
    public async Task<IActionResult> DeleteZone(int branchId, int ruleId, int zoneId) =>
        await service.DeleteZoneAsync(branchId, ruleId, zoneId) ? NoContent() : NotFound();
}
