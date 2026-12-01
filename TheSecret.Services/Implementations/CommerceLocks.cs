using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

// SQL update locks serialize mutations of the same customer's cart/checkout.
// Call only inside a transaction; product locks must be acquired in ID order.
internal static class CommerceLocks
{
    public static async Task UserAsync(ApplicationDbContext db, int userId)
    {
        var user = await db.Users.FromSqlInterpolated($"SELECT * FROM [Users] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {userId}")
            .AsNoTracking().SingleOrDefaultAsync();
        if (user is null || !user.IsActive) throw ApiException.Missing("User not found.");
    }

    public static async Task<Product> ProductAsync(ApplicationDbContext db, int productId) =>
        await db.Products.FromSqlInterpolated($"SELECT * FROM [Products] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {productId}")
            .SingleOrDefaultAsync() ?? throw ApiException.Missing("Product not found.");

    public static async Task<Order> OrderAsync(ApplicationDbContext db, int orderId) =>
        await db.Orders.FromSqlInterpolated($"SELECT * FROM [Orders] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {orderId}")
            .SingleOrDefaultAsync() ?? throw ApiException.Missing("Order not found.");
}
