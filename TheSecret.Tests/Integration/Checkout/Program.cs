using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Checkout;
using TheSecret.Models.DTOs.Settings;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

var database = "TheSecret_Checkout_" + Guid.NewGuid().ToString("N");
var connection = $@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True";
var dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options;
var session = new AuthSession();
var checks = 0;
int userId = 0, productId = 0, addressId = 0, foreignAddressId = 0;
try
{
    var controllerFactory = ActivatorUtilities.CreateFactory(typeof(CheckoutController), Type.EmptyTypes);
    Check(controllerFactory is not null, "MVC can select the checkout controller constructor");
    await using (var db = new ApplicationDbContext(dbOptions))
    {
        await db.Database.MigrateAsync();
        var customer = new User { FullName = "Checkout fixture", Email = "checkout@example.test", PasswordHash = "fixture-only" };
        var other = new User { FullName = "Other fixture", Email = "other@example.test", PasswordHash = "fixture-only" };
        db.Users.AddRange(customer, other);
        var product = new Product { Name = "Checkout gift", SKU = "CHECKOUT-FIXTURE", Price = 1000, StockQuantity = 20, IsActive = true,
            IsDealOfWeek = true, DealPrice = 900 };
        db.Products.Add(product);
        db.StoreSettings.Add(new StoreSetting { StoreName = "The Secret Gift", City = "Kurunegala",
            Address = "Backend fixture street", BaseDeliveryFee = 250, OpeningTime = new TimeOnly(8, 30), ClosingTime = new TimeOnly(19, 30) });
        await db.SaveChangesAsync();
        userId = customer.Id; productId = product.Id;
        var address = new Address { UserId = userId, RecipientName = "Saved name", PhoneNumber = "0771234567",
            AddressLine1 = "Saved fixture street", City = "Kurunegala", IsDefault = true };
        var foreign = new Address { UserId = other.Id, RecipientName = "Other name", PhoneNumber = "0771234567",
            AddressLine1 = "Other street", City = "Kurunegala" };
        db.Addresses.AddRange(address, foreign);
        db.Carts.Add(new Cart { UserId = userId, Items = [new CartItem { ProductId = productId, Quantity = 3 }] });
        await db.SaveChangesAsync();
        addressId = address.Id; foreignAddressId = foreign.Id;
        Check(!db.StoreSettings.Single().IsPickupEnabled, "pickup defaults to disabled");
    }
    var reference = Guid.NewGuid();
    var order = await Place(Request(reference, quantity: 2, fulfillment: "Gift", expected: 2050));
    Check(order.Subtotal == 1800 && order.DeliveryFee == 250 && order.TotalAmount == 2050, "server uses active deal price and configured delivery fee");
    await using (var db = new ApplicationDbContext(dbOptions))
    {
        Check((await db.Products.FindAsync(productId))!.StockQuantity == 18, "stock is reserved once");
        Check(await db.Deliveries.AnyAsync(d => d.OrderId == order.Id && d.Status == "Pending"), "delivery API receives a pending delivery");
        Check((await db.Addresses.FindAsync(order.AddressId))!.RecipientName == "Gift recipient", "gift recipient is saved with the order");
        Check((await db.Addresses.FindAsync(addressId))!.RecipientName == "Saved name", "saved address is unchanged");
        Check(order.CustomerNote!.Contains("Happy birthday") && order.CustomerNote.Contains("Fulfillment: Gift"), "gift message and selection persist");
        Check(order.CustomerNote.Contains("Gift recipient: Gift recipient") && order.CustomerNote.Contains("Recipient phone: 0771234567")
            && order.CustomerNote.Contains("Gift delivery address: Saved fixture street"), "gift recipient and address are visible in admin order notes");
        Check(await db.CartItems.AnyAsync(c => c.Cart.UserId == userId && c.Quantity == 3), "buy now preserves the existing cart");
        Check((await new AddressService(db).GetAllAsync(userId)).Count == 1, "order snapshots stay out of the saved address book");
    }
    var repeated = await Place(Request(reference, quantity: 2, fulfillment: "Gift", expected: 2050));
    Check(repeated.Id == order.Id, "retry returns the original order");
    await using (var db = new ApplicationDbContext(dbOptions))
        Check((await db.Products.FindAsync(productId))!.StockQuantity == 18 && await db.Orders.CountAsync() == 1, "retry cannot duplicate orders or stock changes");

    await Reject(Request(address: foreignAddressId), 404, "another customer's address is rejected");
    await Reject(Request(expected: 1), 409, "a tampered total is rejected");
    await Reject(Request(quantity: 100, expected: 90250), 409, "insufficient stock is rejected");
    await Reject(Request(fulfillment: "Pickup", expected: 900), 400, "disabled pickup cannot be ordered");

    await using (var db = new ApplicationDbContext(dbOptions))
    {
        await new StoreSettingsService(db).UpdateAsync(new UpdateStoreSettingsRequest {
            StoreName = "The Secret Gift", City = "Kurunegala", Address = "Admin updated fixture street",
            DeliveryRadiusKm = 5, BaseDeliveryFee = 250, OpeningTime = new TimeOnly(10, 0), ClosingTime = new TimeOnly(20, 0),
            IsDeliveryEnabled = true, IsPickupEnabled = true
        });
        var options = (OkObjectResult)await Controller(db).Options();
        var json = JsonSerializer.SerializeToElement(options.Value);
        Check(json.GetProperty("IsPickupEnabled").GetBoolean(), "admin can enable pickup");
        var location = json.GetProperty("PickupLocations")[0];
        Check(location.GetProperty("Address").GetString() == "Admin updated fixture street"
            && location.GetProperty("OpeningTime").GetString() == "10:00", "customer options use admin address and opening hours");
    }
    var pickup = await Place(Request(fulfillment: "Pickup", expected: 900));
    int remainingProductId;
    await using (var db = new ApplicationDbContext(dbOptions))
    {
        var remaining = new Product { Name = "Unselected gift", SKU = "UNSELECTED-FIXTURE", Price = 500, StockQuantity = 10, IsActive = true };
        db.Products.Add(remaining);
        await db.SaveChangesAsync();
        var cart = await db.Carts.Include(c => c.Items).SingleAsync(c => c.UserId == userId);
        cart.Items.Single().Quantity = 1;
        cart.Items.Add(new CartItem { ProductId = remaining.Id, Quantity = 2 });
        await db.SaveChangesAsync();
        remainingProductId = remaining.Id;
    }
    CheckoutRequest CartRequest(List<CheckoutCartItem> items) => new() {
        RequestId = Guid.NewGuid(), FromCart = true, CartItems = items, Fulfillment = "Pickup",
        PickupLocationId = "store-1", RecipientName = "Cart customer", PhoneNumber = "0771234567", ExpectedTotal = 900
    };
    await Reject(CartRequest([new() { ProductId = productId, Quantity = 2 }]), 409, "changed selected quantity is rejected");
    await Reject(CartRequest([new() { ProductId = productId, Quantity = 1 }, new() { ProductId = productId, Quantity = 1 }]), 409, "duplicate selected products are rejected");
    await Reject(CartRequest([new() { ProductId = int.MaxValue, Quantity = 1 }]), 409, "products outside the customer's cart are rejected");
    var selectedOrder = await Place(CartRequest([new() { ProductId = productId, Quantity = 1 }]));
    await using (var db = new ApplicationDbContext(dbOptions))
    {
        Check(selectedOrder.Items.Count == 1 && selectedOrder.Subtotal == 900, "checkout purchases only selected cart items");
        var remaining = await db.CartItems.Where(i => i.Cart.UserId == userId).ToListAsync();
        Check(remaining.Count == 1 && remaining[0].ProductId == remainingProductId && remaining[0].Quantity == 2,
            "unselected items stay in the cart after checkout");
    }
    await using (var db = new ApplicationDbContext(dbOptions))
    {
        Check(pickup.DeliveryFee == 0 && pickup.TotalAmount == 900, "pickup has no delivery fee");
        Check(!await db.Deliveries.AnyAsync(d => d.OrderId == pickup.Id), "pickup does not dispatch a delivery");
        Check((await db.Addresses.FindAsync(pickup.AddressId))!.AddressLine1 == "Admin updated fixture street", "pickup uses the configured store location");
        var p = (await db.Products.FindAsync(productId))!;
        p.IsPerishable = true; p.ExpiresAt = DateTime.UtcNow.AddDays(-1); await db.SaveChangesAsync();
    }
    await Reject(Request(), 409, "expired products cannot be ordered");
    await using (var db = new ApplicationDbContext(dbOptions))
    {
        var p = (await db.Products.FindAsync(productId))!;
        p.ExpiresAt = null; p.IsActive = false; await db.SaveChangesAsync();
    }
    await Reject(Request(), 409, "inactive products cannot be ordered");
    int variantProductId, redVariantId, blueVariantId;
    await using (var db = new ApplicationDbContext(dbOptions))
    {
        var product = new Product { Name = "Variant gift", SKU = "VARIANT-FIXTURE", Price = 1000, StockQuantity = 0, IsActive = true };
        db.Products.Add(product); await db.SaveChangesAsync(); variantProductId = product.Id;
        var variants = new ProductVariantService(db);
        var option = await variants.CreateOptionAsync(product.Id, new() { Name = "Color" });
        var red = await variants.AddOptionValueAsync(option.Id, new() { Value = "Red" });
        var blue = await variants.AddOptionValueAsync(option.Id, new() { Value = "Blue" });
        redVariantId = (await variants.CreateVariantAsync(product.Id, new() { SKU = "VARIANT-RED", Price = 1200, StockQuantity = 4, OptionValueIds = [red.Id] })).Id;
        blueVariantId = (await variants.CreateVariantAsync(product.Id, new() { SKU = "VARIANT-BLUE", Price = 1500, StockQuantity = 3, OptionValueIds = [blue.Id] })).Id;
        var cartService = new CartService(db);
        await cartService.AddItemAsync(userId, new() { ProductId = product.Id, ProductVariantId = redVariantId, Quantity = 2 });
        await cartService.AddItemAsync(userId, new() { ProductId = product.Id, ProductVariantId = blueVariantId, Quantity = 1 });
        Check(await db.CartItems.CountAsync(i => i.ProductId == product.Id) == 2, "two variants of the same product remain separate cart lines");
    }
    var variantOrder = await Place(new CheckoutRequest { RequestId = Guid.NewGuid(), FromCart = true,
        CartItems = [new() { ProductId = variantProductId, ProductVariantId = redVariantId, Quantity = 2 }],
        Fulfillment = "Pickup", PickupLocationId = "store-1", RecipientName = "Variant customer", PhoneNumber = "0771234567", ExpectedTotal = 2400 });
    await using (var db = new ApplicationDbContext(dbOptions))
    {
        Check(variantOrder.Subtotal == 2400 && variantOrder.Items.Single().ProductVariantId == redVariantId, "checkout uses selected variant price and identity");
        Check(variantOrder.Items.Single().ProductName.Contains("Red"), "order retains the selected color and variant SKU");
        Check((await db.ProductVariants.FindAsync(redVariantId))!.StockQuantity == 2 && (await db.ProductVariants.FindAsync(blueVariantId))!.StockQuantity == 3, "checkout deducts only the selected variant stock");
        Check(await db.CartItems.AnyAsync(i => i.ProductId == variantProductId && i.ProductVariantId == blueVariantId), "unselected variant stays in the cart");
        var scheduling = new DeliveryOptionsService(db, TimeProvider.System, Microsoft.Extensions.Options.Options.Create(new TheSecret.Models.Configuration.DeliverySchedulingSettings()));
        await new OrderService(db, null!, scheduling).CancelAsync(variantOrder.Id, userId);
        Check((await db.ProductVariants.FindAsync(redVariantId))!.StockQuantity == 4, "cancellation restores selected variant stock");
    }
    var invalid = new CheckoutRequest { ProductId = productId, Quantity = 0,
        RecipientName = "Fixture", PhoneNumber = "invalid", Fulfillment = "Invalid" };
    Check(!Validator.TryValidateObject(invalid, new ValidationContext(invalid), [], true),
        "invalid quantity, phone and fulfillment fail API model validation");
    Console.WriteLine($"Passed {checks} checkout checks against an isolated disposable database.");
}
finally
{
    // Only the uniquely named database created by this test is removed.
    if (!database.StartsWith("TheSecret_Checkout_")) throw new InvalidOperationException("Unexpected test database.");
    await using var cleanup = new ApplicationDbContext(dbOptions);
    await cleanup.Database.EnsureDeletedAsync();
}

CheckoutController Controller(ApplicationDbContext db) => new(db, session,
    new DeliveryOptionsService(db, TimeProvider.System, Microsoft.Extensions.Options.Options.Create(new TheSecret.Models.Configuration.DeliverySchedulingSettings()))) {
    ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext {
        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "Fixture"))
    } }
};
CheckoutRequest Request(Guid? reference = null, int quantity = 1, string fulfillment = "Self", decimal expected = 1150, int? address = null) => new() {
    RequestId = reference ?? Guid.NewGuid(), ProductId = productId, Quantity = quantity, Fulfillment = fulfillment,
    AddressId = fulfillment == "Pickup" ? null : address ?? addressId, PickupLocationId = fulfillment == "Pickup" ? "store-1" : null,
    RecipientName = "Gift recipient", PhoneNumber = "0771234567", GiftMessage = "Happy birthday", ExpectedTotal = expected
};
async Task<Order> Place(CheckoutRequest request) {
    await using var db = new ApplicationDbContext(dbOptions);
    return (Order)((ObjectResult)await Controller(db).PlaceOrder(request)).Value!;
}
async Task Reject(CheckoutRequest request, int status, string label) {
    try { await Place(request); throw new Exception("Expected rejection: " + label); }
    catch (ApiException error) { Check(error.StatusCode == status, label); }
}
void Check(bool condition, string label) {
    if (!condition) throw new Exception("Failed: " + label);
    checks++; Console.WriteLine("PASS " + label);
}
