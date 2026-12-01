using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.API.Services.Returns;
namespace TheSecret.API.Controllers;
[ApiController]
public class ProductReturnPolicyController(ApplicationDbContext db, ReturnPolicyService service) : ControllerBase
{
    [HttpGet("api/products/{productId:int}/return-policy")]
    public async Task<IActionResult> Get(int productId)
    {
        var p = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == productId && x.IsActive);
        return p is null ? NotFound() : Ok(await service.ResolveAsync(p.Id, p.SubCategoryId, p.CategoryId ?? 0));
    }
}
