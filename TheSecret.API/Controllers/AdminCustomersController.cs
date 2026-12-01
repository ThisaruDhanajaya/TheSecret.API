using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/customers")]
public sealed class AdminCustomersController(IAdminDirectoryService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await service.CustomersAsync(cancellationToken));
}
