using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using TheSecret.API.Models.Returns;
using TheSecret.API.Services.Returns;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using Xunit;

namespace TheSecret.Tests;

public class ReturnAdminContextTests
{
    [Fact]
    public async Task ContextIncludesOnlyAssociatedCustomerAddressAndProductsWithoutAccountSecrets()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Users.AddRange(new User { Id = 1, FullName = "Return buyer", Email = "buyer@example.test", PhoneNumber = "0771234567", PasswordHash = "private-password-hash" },
            new User { Id = 2, FullName = "Other customer", Email = "other@example.test" });
        db.Addresses.Add(new Address { Id = 3, UserId = 1, RecipientName = "Gift recipient", PhoneNumber = "0777654321", AddressLine1 = "15 Flower Road", City = "Colombo" });
        db.Products.Add(new Product { Id = 4, Name = "Gift box", SKU = "GIFT-4", Description = "Celebration gift box" });
        db.ProductImages.Add(new ProductImage { ProductId = 4, ImageUrl = "/api/media/images/gift.png", IsPrimary = true });
        db.Orders.Add(new Order { Id = 7, UserId = 1, AddressId = 3, Status = "Delivered", PaymentStatus = "Paid", TotalAmount = 900 });
        db.ProductReturns.Add(new ProductReturn { Id = 9, OrderId = 7, CustomerId = "1", Description = "The box arrived damaged", Items = [new ReturnItem { ProductId = 4, OrderItemId = 11, ProductName = "Gift box", Quantity = 1, UnitPrice = 900 }] });
        await db.SaveChangesAsync();
        var gateway = new ReturnOrderGateway(db);
        var service = new ReturnManagementService(db, new ReturnPolicyService(db, gateway), gateway);
        var json = JsonSerializer.SerializeToElement(await service.GetAdminContextAsync(9), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal("Return buyer", json.GetProperty("customer").GetProperty("fullName").GetString());
        Assert.Equal("0771234567", json.GetProperty("customer").GetProperty("phoneNumber").GetString());
        Assert.Equal("15 Flower Road", json.GetProperty("address").GetProperty("addressLine1").GetString());
        Assert.Equal("GIFT-4", json.GetProperty("products")[0].GetProperty("sku").GetString());
        Assert.DoesNotContain("private-password-hash", json.GetRawText());
        Assert.DoesNotContain("other@example.test", json.GetRawText());
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.GetAdminContextAsync(404));
    }
}
