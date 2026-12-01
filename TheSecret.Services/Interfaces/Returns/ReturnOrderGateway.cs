using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
namespace TheSecret.API.Services.Returns;
public record ReturnOrder(int OrderId, string CustomerId, bool IsDelivered, DateTime? DeliveredAt);
public record ReturnOrderItem(int OrderItemId, int ProductId, string ProductName, int Quantity, decimal PaidUnitAmount, int? SubcategoryId, int CategoryId);
public interface IReturnOrderGateway
{
    Task<ReturnOrder?> GetOrderAsync(int id);
    Task<ReturnOrderItem?> GetOrderItemAsync(int orderId, int itemId);
    Task<bool> CategoryExistsAsync(int id);
    Task<bool> SubcategoryExistsAsync(int id);
    Task<bool> ProductExistsAsync(int id);
}
public class ReturnOrderGateway(ApplicationDbContext db) : IReturnOrderGateway
{
    public async Task<ReturnOrder?> GetOrderAsync(int id)
    {
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        if (order is null) return null;
        var delivered = await db.Deliveries.Where(x => x.OrderId == id).Select(x => x.DeliveredAt).FirstOrDefaultAsync();
        return new(id, order.UserId.ToString(), order.Status == "Delivered", delivered);
    }
    public async Task<ReturnOrderItem?> GetOrderItemAsync(int orderId, int itemId)
    {
        var item = await db.OrderItems.AsNoTracking().SingleOrDefaultAsync(x => x.Id == itemId && x.OrderId == orderId);
        if (item is null) return null;
        var product = await db.Products.AsNoTracking().SingleAsync(x => x.Id == item.ProductId);
        var order = await db.Orders.AsNoTracking().SingleAsync(x => x.Id == orderId);
        // Allocate the order discount proportionally; never refund delivery or COD fees.
        var paid = order.Subtotal > 0 ? item.LineTotal / item.Quantity * Math.Max(0, 1 - order.DiscountAmount / order.Subtotal) : 0;
        return new(item.Id, item.ProductId, item.ProductName, item.Quantity, decimal.Round(paid, 2, MidpointRounding.ToZero), product.SubCategoryId, product.CategoryId ?? 0);
    }
    public Task<bool> CategoryExistsAsync(int id) => db.Categories.AnyAsync(x => x.Id == id);
    public Task<bool> SubcategoryExistsAsync(int id) => db.SubCategories.AnyAsync(x => x.Id == id);
    public Task<bool> ProductExistsAsync(int id) => db.Products.AnyAsync(x => x.Id == id);
}
