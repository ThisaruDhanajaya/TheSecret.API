using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
namespace TheSecret.API.Controllers;
[ApiController,Authorize(Roles="Admin"),Route("api/admin/custom-request-customers")]
public class CustomRequestCustomersController(ApplicationDbContext db):ControllerBase
{
    [HttpGet] public async Task<IActionResult> List() => Ok(await db.Users.AsNoTracking().Where(x=>db.CakeRequests.Any(c=>c.CustomerId==x.Id) || db.CustomGiftBoxes.Any(g=>g.CustomerId==x.Id.ToString())).Select(x=>new {x.Id,x.FullName,x.Email,x.PhoneNumber}).ToListAsync());
}
