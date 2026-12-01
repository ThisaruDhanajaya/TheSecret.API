using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Cart;
using TheSecret.Models.DTOs.Checkout;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

var database = "TheSecret_Cart_" + Guid.NewGuid().ToString("N");
var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(
    $@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True").Options;
int user = 0, other = 0, chocolate = 0, roses = 0, address = 0, foreignItem = 0;
var checks = 0;
try
{
    await using (var db = new ApplicationDbContext(options))
    {
        await db.Database.MigrateAsync();
        var a = new User { FullName = "Cart fixture", Email = "cart@example.test", PasswordHash = "fixture" };
        var b = new User { FullName = "Other fixture", Email = "other@example.test", PasswordHash = "fixture" };
        db.Users.AddRange(a, b);
        var p = new Product { Name = "Chocolate gift", SKU = "CART-CHOC", Price = 1000, DealPrice = 900, IsDealOfWeek = true, StockQuantity = 20, IsActive = true };
        var q = new Product { Name = "Rose bouquet", SKU = "CART-ROSE", Price = 400, StockQuantity = 10, IsActive = true };
        p.Images = [new ProductImage { ImageUrl = "/api/images/other", SortOrder = 0 }, new ProductImage { ImageUrl = "/api/images/primary", SortOrder = 1, IsPrimary = true }];
        db.Products.AddRange(p, q);
        db.StoreSettings.Add(new StoreSetting { StoreName = "The Secret Gift", City = "Kurunegala", Address = "Backend fixture", BaseDeliveryFee = 250, IsPickupEnabled = true });
        await db.SaveChangesAsync();
        user = a.Id; other = b.Id; chocolate = p.Id; roses = q.Id;
        var dest = new Address { UserId = user, RecipientName = "Fixture", PhoneNumber = "0771234567", AddressLine1 = "Fixture street", City = "Kurunegala" };
        var foreign = new CartItem { ProductId = chocolate, Quantity = 1 };
        db.Addresses.Add(dest); db.Carts.Add(new Cart { UserId = other, Items = [foreign] });
        await db.SaveChangesAsync(); address = dest.Id; foreignItem = foreign.Id;
    }
    var empty = await Read();
    Check(empty.Items.Count == 0 && empty.UserId == user && empty.Subtotal == 0, "empty cart response belongs to the signed-in customer");
    await Add(chocolate, 1); await Add(chocolate, 1); await Add(roses, 1);
    var cart = await Read();
    Check(cart.Items.Count == 2 && cart.ItemCount == 3, "adding the same product merges quantities");
    Check(cart.Subtotal == 2200 && cart.Items.Single(i => i.ProductId == chocolate).UnitPrice == 900, "cart uses current active deal prices");
    Check(cart.Items.Single(i => i.ProductId == chocolate).ImageUrl == "/api/images/primary", "cart includes the primary product photo");
    Check(cart.Items.All(i => i.IsAvailable) && cart.Items.Any(i => i.Name == "Rose bouquet"), "cart includes product names and availability");
    var item = cart.Items.Single(i => i.ProductId == chocolate).Id;
    await using (var db = new ApplicationDbContext(options))
    {
        var svc = new CartService(db);
        Check(!await svc.UpdateItemAsync(user, foreignItem, 2) && !await svc.RemoveItemAsync(user, foreignItem), "customers cannot edit or delete another cart's items");
        Check(await svc.UpdateItemAsync(user, item, 3), "quantity updates use the cart item ID");
    }
    Check((await Read()).Subtotal == 3100, "quantity changes recalculate server totals");
    await using (var db = new ApplicationDbContext(options)) await new CartService(db).UpdateItemAsync(user, item, 2);
    await RejectAction(() => Add(chocolate, -1), 400, "negative additions are rejected");
    await RejectAction(() => Add(chocolate, 100), 400, "merged quantities above 100 are rejected");
    await Reject(Request(total: 1), 409, "a changed or tampered total is rejected");
    await Reject(Request(items: [new CheckoutCartItem { ProductId = chocolate, Quantity = 1 }]), 409, "a stale reviewed cart cannot create an order");
    await using (var db = new ApplicationDbContext(options))
    {
        var p = (await db.Products.FindAsync(roses))!; p.IsActive = false; await db.SaveChangesAsync();
    }
    Check(!(await Read()).Items.Single(i => i.ProductId == roses).IsAvailable, "inactive products remain visible but unavailable");
    await Reject(Request(), 409, "one unavailable line rejects the entire cart order");
    await using (var db = new ApplicationDbContext(options))
    {
        Check((await db.Products.FindAsync(chocolate))!.StockQuantity == 20 && await db.Orders.CountAsync() == 0 && await db.CartItems.CountAsync(i => i.Cart.UserId == user) == 2,
            "failed checkout rolls back all stock and preserves the cart");
        (await db.Products.FindAsync(roses))!.IsActive = true; await db.SaveChangesAsync();
    }
    var request = Request();
    var placed = await Task.WhenAll(Place(request), Place(request));
    Check(placed[0].Id == placed[1].Id, "simultaneous retries return the same order");
    var order = placed[0];
    Check(order.Items.Count == 2 && order.Items.Sum(i => i.Quantity) == 3, "checkout places every cart line in one order");
    Check(order.Subtotal == 2200 && order.DeliveryFee == 250 && order.TotalAmount == 2450, "delivery is charged once for the complete cart");
    Check(order.CustomerNote!.Contains("Gift message: Happy birthday"), "cart checkout preserves gift information");
    Check((await Read()).ItemCount == 0, "successful checkout clears the customer cart");
    await using (var db = new ApplicationDbContext(options))
    {
        Check(await db.Orders.CountAsync() == 1 && (await db.Products.FindAsync(chocolate))!.StockQuantity == 18 && (await db.Products.FindAsync(roses))!.StockQuantity == 9,
            "cart order reserves each quantity exactly once");
        Check(await db.Deliveries.CountAsync(d => d.OrderId == order.Id) == 1, "one delivery is created for the cart order");
        Check(await db.CartItems.AnyAsync(i => i.Id == foreignItem && i.Quantity == 1), "another customer's basket remains unchanged");
    }
    Check((await Place(request)).Id == order.Id, "retry after cart clearing still finds the original order");
    await Reject(Request(), 400, "an empty cart cannot be checked out again");
    await Add(roses, 1);
    var pickup = await Place(Request(items: [new CheckoutCartItem { ProductId = roses, Quantity = 1 }], pickup: true, total: 400));
    await using (var db = new ApplicationDbContext(options))
    {
        Check(pickup.DeliveryFee == 0 && !await db.Deliveries.AnyAsync(d => d.OrderId == pickup.Id), "cart pickup uses store settings without delivery charges");
        var p = (await db.Products.FindAsync(chocolate))!; p.IsPerishable = true; p.ExpiresAt = DateTime.UtcNow.AddDays(-1); await db.SaveChangesAsync();
    }
    await RejectAction(() => Add(chocolate, 1), 409, "expired products cannot be added");
    await Add(roses, 1); var removable = (await Read()).Items.Single();
    await using (var db = new ApplicationDbContext(options)) Check(await new CartService(db).RemoveItemAsync(user, removable.Id), "customer can remove their cart item");
    Check((await Read()).ItemCount == 0, "removed items disappear from the cart");
    Console.WriteLine($"Passed {checks} cart checks against an isolated disposable database.");
}
finally
{
    if (!database.StartsWith("TheSecret_Cart_")) throw new InvalidOperationException("Unexpected database.");
    await using var cleanup = new ApplicationDbContext(options); await cleanup.Database.EnsureDeletedAsync();
}
ControllerContext Context() => new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString())], "Fixture")) } };
async Task<CartResponse> Read() {
    await using var db = new ApplicationDbContext(options);
    var controller = new CartController(new CartService(db), db) { ControllerContext = Context() };
    return (CartResponse)((OkObjectResult)await controller.Get()).Value!;
}
async Task Add(int id, int quantity) { await using var db = new ApplicationDbContext(options); await new CartService(db).AddItemAsync(user, new AddCartItemRequest { ProductId = id, Quantity = quantity }); }
CheckoutRequest Request(decimal total = 2450, List<CheckoutCartItem>? items = null, bool pickup = false) => new() {
    RequestId = Guid.NewGuid(), FromCart = true, CartItems = items ?? [new CheckoutCartItem { ProductId = chocolate, Quantity = 2 }, new CheckoutCartItem { ProductId = roses, Quantity = 1 }],
    Fulfillment = pickup ? "Pickup" : "Gift", PickupLocationId = pickup ? "store-1" : null, AddressId = pickup ? null : address,
    RecipientName = "Gift recipient", PhoneNumber = "0771234567", GiftMessage = "Happy birthday", ExpectedTotal = total
};
async Task<Order> Place(CheckoutRequest request) {
    await using var db = new ApplicationDbContext(options);
    return (Order)((ObjectResult)await new CheckoutController(db, new AuthSession(),
        new DeliveryOptionsService(db, TimeProvider.System, Microsoft.Extensions.Options.Options.Create(new TheSecret.Models.Configuration.DeliverySchedulingSettings()))) { ControllerContext = Context() }.PlaceOrder(request)).Value!;
}
async Task Reject(CheckoutRequest request, int status, string label) => await RejectAction(async () => { await Place(request); }, status, label);
async Task RejectAction(Func<Task> action, int status, string label) {
    try { await action(); throw new Exception("Expected rejection: " + label); } catch (ApiException error) { Check(error.StatusCode == status, label); }
}
void Check(bool condition, string label) { if (!condition) throw new Exception("Failed: " + label); checks++; Console.WriteLine("PASS " + label); }
