
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Products;
using TheSecret.Services.Interfaces;
using System.ComponentModel.DataAnnotations;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController(IProductService productService, ApplicationDbContext context) : ControllerBase
{
    [HttpGet]
    public IActionResult GetProducts([FromQuery] int? branchId = null)
    {
        return Ok(productService.GetAll(branchId, availableOnly: !User.IsInRole("Admin")));
    }

    [HttpGet("{id:int}")]
    public IActionResult GetProduct(int id)
    {
        var product = productService.GetById(id, availableOnly: !User.IsInRole("Admin"));

        if (product == null)
            return NotFound();

        return Ok(product);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public IActionResult AddProduct([FromBody] ProductRequest input)
    {
        var product = productService.Create(input);

        return CreatedAtAction(
            nameof(GetProduct),
            new { id = product.Id },
            product
        );
    }
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public IActionResult UpdateProduct(int id, [FromBody] ProductRequest input)
    {
        var product = productService.Update(id, input);
        return product is null ? NotFound() : Ok(product);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public IActionResult DeleteProduct(int id)
    {
        return productService.Delete(id) ? NoContent() : NotFound();
    }

    [HttpGet("deals-of-week")]
    [HttpGet("weekly-deals")]
    public async Task<IActionResult> GetDealsOfWeek([FromQuery, Range(1, 50)] int limit = 12) =>
        Ok(await productService.GetWeeklyDealsAsync(limit));

    [HttpGet("top-selling")]
    public async Task<IActionResult> GetTopSelling([FromQuery, Range(1, 50)] int limit = 8, [FromQuery, Range(1, 365)] int days = 30) =>
        Ok(await productService.GetTopSellingAsync(limit, days));

    [HttpGet("featured")]
    public async Task<IActionResult> GetFeaturedProducts([FromQuery, Range(1, 50)] int limit = 12) =>
        Ok(await productService.GetFeaturedAsync(limit));

    [HttpPut("{id:int}/featured")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateFeatured(int id, [FromBody] UpdateFeaturedRequest request)
    {
        var product = await productService.UpdateFeaturedAsync(id, request);
        return product is null ? NotFound() : Ok(product);
    }


    // GET: api/products/recommended
[HttpGet("recommended")]
public async Task<IActionResult> GetRecommendedProducts(
    [FromQuery] int? categoryId = null,
    [FromQuery] int limit = 8)
{
    limit = Math.Clamp(limit, 1, 20);
    var now = DateTime.UtcNow;

    var products = await context.Products
        .AsNoTracking()
        .Where(p => p.IsActive && p.Price > 0 && p.StockQuantity > 0)
        .Where(p => (!p.IsPerishable || !p.ExpiresAt.HasValue || p.ExpiresAt > now)
            && (!p.BranchInventoryEnabled || p.BranchProducts.Any(b => b.Branch.IsActive && b.IsAvailable && b.StockQuantity > b.ReservedQuantity
                && (b.Branch.AllowPickup && b.AllowPickup || b.Branch.AllowDelivery && b.AllowHomeDelivery))))
        .OrderByDescending(p =>
            categoryId.HasValue &&
            p.CategoryId == categoryId.Value)
        .ThenByDescending(p => p.IsFeatured)
        .ThenByDescending(p => p.CreatedAt)
        .ThenBy(p => p.Id)
        .Take(limit)
        .Select(p => new RecommendedProductResponse
        {
            Id = p.Id,
            Name = p.Name,
            Price = p.Price,
            DealPrice =
                p.IsDealOfWeek &&
                p.DealPrice.HasValue &&
                p.DealPrice > 0 &&
                p.DealPrice < p.Price &&
                (!p.DealStartDate.HasValue ||
                    p.DealStartDate <= now) &&
                (!p.DealEndDate.HasValue ||
                    p.DealEndDate >= now)
                    ? p.DealPrice
                    : null,
            CategoryId = p.CategoryId,
            IsFeatured = p.IsFeatured,
            ImageUrl = p.Images
                .OrderByDescending(i => i.IsPrimary)
                .ThenBy(i => i.SortOrder)
                .Select(i => i.ImageUrl)
                .FirstOrDefault()
        })
        .ToListAsync();

    return Ok(products);
}


[HttpGet("new-arrivals")]
public async Task<IActionResult> GetNewArrivals(
    [FromQuery] int limit = 8)
{
    limit = Math.Clamp(limit, 1, 24);

    var now = DateTime.UtcNow;

    var products = await context.Products
        .AsNoTracking()
        .Where(p => p.IsActive && p.Price > 0 && p.StockQuantity > 0)
        .Where(p => (!p.IsPerishable || !p.ExpiresAt.HasValue || p.ExpiresAt > now)
            && (!p.BranchInventoryEnabled || p.BranchProducts.Any(b => b.Branch.IsActive && b.IsAvailable && b.StockQuantity > b.ReservedQuantity
                && (b.Branch.AllowPickup && b.AllowPickup || b.Branch.AllowDelivery && b.AllowHomeDelivery))))
        .OrderByDescending(p => p.CreatedAt)
        .ThenByDescending(p => p.Id)
        .Take(limit)
        .Select(p => new NewArrivalProductResponse
        {
            Id = p.Id,
            Name = p.Name,
            Description = p.Description,
            Price = p.Price,
            StockQuantity = p.StockQuantity,
            CategoryId = p.CategoryId,
            CreatedAt = p.CreatedAt,

            DealPrice =
                p.IsDealOfWeek &&
                p.DealPrice.HasValue &&
                p.DealPrice > 0 &&
                p.DealPrice < p.Price &&
                (!p.DealStartDate.HasValue ||
                 p.DealStartDate <= now) &&
                (!p.DealEndDate.HasValue ||
                 p.DealEndDate >= now)
                    ? p.DealPrice
                    : null,

            ImageUrl = p.Images
                .OrderByDescending(i => i.IsPrimary)
                .ThenBy(i => i.SortOrder)
                .Select(i => i.ImageUrl)
                .FirstOrDefault()
        })
        .ToListAsync();

    return Ok(products);
}
}
