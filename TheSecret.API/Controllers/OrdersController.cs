using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Orders;
using TheSecret.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;

namespace TheSecret.API.Controllers;

[ApiController, Authorize, Route("api/orders")]
public sealed class OrdersController(IOrderService service) : ControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPost]
    public async Task<IActionResult> Create(CreateOrderRequest request)
    {
        var order = await service.CreateAsync(UserId, request);
        return CreatedAtAction(nameof(Get), new { orderId = order.Id }, order);
    }

    [HttpGet]
    public async Task<IActionResult> List() => Ok(await service.GetMyOrdersAsync(UserId));

    [HttpGet("{orderId:int}")]
    public async Task<IActionResult> Get(int orderId)
    {
        var order = await service.GetByIdAsync(orderId, UserId);
        return order is null ? NotFound() : Ok(order);
    }

    [HttpPatch("{orderId:int}/cancel")]
    public async Task<IActionResult> Cancel(int orderId) => await service.CancelAsync(orderId, UserId) ? NoContent() : NotFound();
}

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/orders")]
public sealed class AdminOrdersController(IOrderService service, ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List() => Ok(await db.Orders.AsNoTracking()
        .OrderByDescending(o => o.Id).Select(o => new {
            o.Id, o.UserId, o.CreatedAt, o.AddressId, o.BranchId, o.BranchName, o.BranchCode,
            o.BranchAddress, o.Fulfillment, o.DeliveryOption, o.RequestedDeliveryAt,
            o.Status, o.PaymentStatus, o.Subtotal, o.DeliveryFee, o.CodFee,
            o.DiscountAmount, o.CouponCode, o.TotalAmount, o.CustomerNote, o.Items,
            CustomerName = db.Users.Where(u => u.Id == o.UserId).Select(u => u.FullName).FirstOrDefault(),
            CustomerEmail = db.Users.Where(u => u.Id == o.UserId).Select(u => u.Email).FirstOrDefault(),
            CustomerPhone = db.Users.Where(u => u.Id == o.UserId).Select(u => u.PhoneNumber).FirstOrDefault(),
            Address = db.Addresses.Where(a => a.Id == o.AddressId && a.UserId == o.UserId)
                .Select(a => new { a.RecipientName, a.PhoneNumber, a.AddressLine1, a.AddressLine2,
                    a.City, a.District, a.PostalCode }).FirstOrDefault(),
            DeliveryId = db.Deliveries.Where(d => d.OrderId == o.Id).Select(d => (int?)d.Id).FirstOrDefault(),
            DeliveryStatus = db.Deliveries.Where(d => d.OrderId == o.Id).Select(d => d.Status).FirstOrDefault()
        }).ToListAsync());

    [HttpPatch("{orderId:int}/status")]
    public async Task<IActionResult> Status(int orderId, UpdateOrderStatusRequest request) =>
        await service.UpdateStatusAsync(orderId, request.Status) ? NoContent() : NotFound();
}
