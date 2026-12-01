using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Cart;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;
using TheSecret.Data.Context;
using TheSecret.Services.Implementations;
using Microsoft.EntityFrameworkCore;

namespace TheSecret.API.Controllers;

[ApiController, Authorize, Route("api/cart")]
public sealed class CartController(ICartService service, ApplicationDbContext db) : ControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] int? branchId = null)
    {
        var cart = await service.GetCartAsync(UserId) ?? new Cart { UserId = UserId };
        var ids = cart.Items.Select(item => item.ProductId).ToList();
        var products = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id))
            .Select(p => new { Product = p, ImageUrl = p.Images.OrderByDescending(i => i.IsPrimary)
                .ThenBy(i => i.SortOrder).ThenBy(i => i.Id).Select(i => i.ImageUrl).FirstOrDefault() }).ToListAsync();
        var now = DateTime.UtcNow;
        var variantIds = cart.Items.Where(i => i.ProductVariantId.HasValue).Select(i => i.ProductVariantId!.Value).ToList();
        var variants = await db.ProductVariants.AsNoTracking().Include(v => v.Images).Where(v => variantIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id);
        var branchStock = await db.BranchProducts.AsNoTracking().Where(b => ids.Contains(b.ProductId) && b.Branch.IsActive && b.IsAvailable
            && (!branchId.HasValue || b.BranchId == branchId) && (b.Branch.AllowPickup && b.AllowPickup || b.Branch.AllowDelivery && b.AllowHomeDelivery))
            .Select(b => new { b.ProductId, Available = b.StockQuantity - b.ReservedQuantity }).ToListAsync();
        return Ok(new CartResponse {
            Id = cart.Id, UserId = cart.UserId, UpdatedAt = cart.UpdatedAt,
            Items = cart.Items.OrderBy(item => item.ProductId).Select(item => {
                var entry = products.Find(p => p.Product.Id == item.ProductId);
                var product = entry?.Product;
                var variant = item.ProductVariantId is int variantId ? variants.GetValueOrDefault(variantId) : null;
                var validVariant = product?.HasVariants == true ? variant is { IsActive: true } && variant.ProductId == item.ProductId && variant.Price > 0 : !item.ProductVariantId.HasValue;
                var stock = product is { BranchInventoryEnabled: true }
                    ? branchStock.Where(b => b.ProductId == item.ProductId).Select(b => b.Available).DefaultIfEmpty().Max()
                    : branchId.HasValue ? 0 : product?.StockQuantity ?? 0;
                if (product?.HasVariants == true) stock = Math.Min(stock, variant?.StockQuantity ?? 0);
                return new CartLineResponse { Id = item.Id, CartId = cart.Id, ProductId = item.ProductId, ProductVariantId = item.ProductVariantId,
                    Name = (product?.Name ?? "Unavailable product") + (variant is null ? "" : " — " + variant.SKU), ImageUrl = variant?.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).FirstOrDefault()?.ImageUrl ?? entry?.ImageUrl,
                    UnitPrice = variant?.Price ?? (product is null ? 0 : ProductPricing.UnitPrice(product, now)),
                    RegularPrice = variant?.CompareAtPrice ?? variant?.Price ?? product?.Price ?? 0, Quantity = item.Quantity, StockQuantity = stock,
                    IsAvailable = validVariant && product is { IsActive: true } && (variant?.Price ?? product.Price) > 0 && stock >= item.Quantity
                        && (!product.IsPerishable || !product.ExpiresAt.HasValue || product.ExpiresAt > now) };
            }).ToList()
        });
    }

    [HttpPost("items")]
    public async Task<IActionResult> Add(AddCartItemRequest request) => StatusCode(201, await service.AddItemAsync(UserId, request));

    [HttpPut("items/{itemId:int}")]
    public async Task<IActionResult> Update(int itemId, UpdateCartItemRequest request) =>
        await service.UpdateItemAsync(UserId, itemId, request.Quantity) ? NoContent() : NotFound();

    [HttpDelete("items/{itemId:int}")]
    public async Task<IActionResult> Remove(int itemId) => await service.RemoveItemAsync(UserId, itemId) ? NoContent() : NotFound();

    [HttpDelete]
    public async Task<IActionResult> Clear() { await service.ClearCartAsync(UserId); return NoContent(); }
}
