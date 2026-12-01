using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.DTOs.Branches;
using TheSecret.Models.DTOs.Cart;
using TheSecret.Models.DTOs.Checkout;
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Models.DTOs.Orders;
using TheSecret.Models.DTOs.Products;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

var name = "TheSecret_Branches_" + Guid.NewGuid().ToString("N");
var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(
    $@"Server=(localdb)\MSSQLLocalDB;Database={name};Trusted_Connection=True;TrustServerCertificate=True").Options;
var checks = 0;
int category = 0, user = 0, other = 0, address = 0, otherAddress = 0, legacyId = 0;
int kurunegala = 0, colombo = 0, kandy = 0, productId = 0;
try
{
    await using (var db = new ApplicationDbContext(options))
    {
        await db.GetService<IMigrator>().MigrateAsync("20261113092912_AddCategoryDeliveryPolicies");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Products (Name,SKU,Price,StockQuantity) VALUES ('Existing product','BR-LEGACY',100,8);
            INSERT INTO Users (FullName,Email,PasswordHash,Role,IsActive,CreatedAt) VALUES ('Fixture','branches@example.test','fixture','Customer',1,SYSUTCDATETIME());
            INSERT INTO Addresses (UserId,RecipientName,PhoneNumber,AddressLine1,City,IsDefault) SELECT Id,'Fixture','0771234567','Street','City',1 FROM Users;
            INSERT INTO Orders (UserId,SessionVersion,AddressId,CreatedAt,Status,PaymentStatus,Subtotal,DeliveryFee,DiscountAmount,TotalAmount)
              SELECT u.Id,'',a.Id,SYSUTCDATETIME(),'Pending','Pending',200,0,0,200 FROM Users u JOIN Addresses a ON a.UserId=u.Id;
            INSERT INTO OrderItems (OrderId,ProductId,ProductName,Quantity,UnitPrice,LineTotal) SELECT o.Id,p.Id,p.Name,2,100,200 FROM Orders o CROSS JOIN Products p;
            """);
        await db.Database.MigrateAsync();
        var legacy = await db.Products.SingleAsync(); legacyId = legacy.Id;
        Check(legacy.StockQuantity == 8 && !legacy.BranchInventoryEnabled, "schema upgrade preserves existing available inventory");
        Check(!await db.Branches.AnyAsync() && !await db.BranchProducts.AnyAsync(), "migration invents no branches or inventory assignments");
        var existing = await db.Orders.SingleAsync(); user = existing.UserId; address = existing.AddressId;
        Check(existing.BranchId == null && existing.Items.Count == 0, "historical orders retain an unknown fulfillment branch");
        var c = new Category { Name = "Branch gifts", Slug = "branch-gifts" };
        db.Categories.Add(c);
        var customer = new User { FullName = "Other", Email = "branches-other@example.test", PasswordHash = "fixture" };
        db.Users.Add(customer);
        db.StoreSettings.Add(new StoreSetting { Address = "Original store", IsPickupEnabled = true, BaseDeliveryFee = 25 });
        await db.SaveChangesAsync(); category = c.Id; other = customer.Id;
        var otherDest = new Address { UserId = other, RecipientName = "Other", PhoneNumber = "0771234567", AddressLine1 = "Other street", City = "Other city" };
        db.Addresses.Add(otherDest); await db.SaveChangesAsync(); otherAddress = otherDest.Id;
    }
    kurunegala = (await BranchSave(null, Branch("Kurunegala", "KUR"))).Id;
    colombo = (await BranchSave(null, Branch("Colombo", "COL"))).Id;
    kandy = (await BranchSave(null, Branch("Kandy", "KAN", delivery: false))).Id;
    await Reject(() => BranchSave(null, Branch("Duplicate", "kur")), 409, "branch codes are normalized and unique");
    await using (var db = new ApplicationDbContext(options))
    {
        Check((await new BranchService(db, TimeProvider.System).GetAllAsync()).Count == 3, "admin can explicitly configure three independent branches");
        Check(await new BranchService(db, TimeProvider.System).BackfillLegacyAsync(kurunegala, new LegacyBranchBackfillRequest { ProductIds = [legacyId] }) == 1,
            "explicit backfill transfers an existing product");
    }
    var transferred = (await Assignments(legacyId)).Single();
    Check(transferred.StockQuantity == 10 && transferred.ReservedQuantity == 2 && transferred.AvailableStockQuantity == 8,
        "backfill preserves available stock and pending reservations without duplicating inventory");
    await using (var db = new ApplicationDbContext(options))
    {
        Check(await db.OrderItems.AllAsync(i => i.BranchProductId == transferred.Id), "backfill anchors legacy reservation restoration to its inventory assignment");
        Check(await new BranchService(db, TimeProvider.System).BackfillLegacyAsync(kurunegala, new LegacyBranchBackfillRequest { ProductIds = [legacyId] }) == 0,
            "backfill retries do not overwrite branch stock");
    }
    await Reject(() => Patch(legacyId, kurunegala, new UpdateBranchProductRequest { StockQuantity = 1 }), 409, "stock cannot be reduced below reserved quantities");
    await using (var db = new ApplicationDbContext(options))
        await Orders(db).CancelAsync((await db.Orders.SingleAsync()).Id, user);
    Check((await Assignments(legacyId)).Single().AvailableStockQuantity == 10, "legacy cancellation returns stock to the transferred branch exactly once");

    productId = Create(Product("BR-MULTI", [Assignment(kurunegala, 20, preparation: 2), Assignment(colombo, 15), Assignment(kandy, 8, delivery: false)])).Id;
    var assigned = await Assignments(productId);
    Check(assigned.Count == 3 && assigned.Sum(b => b.AvailableStockQuantity) == 43 && await Stock(productId) == 43,
        "one product can be created atomically in three branches with a derived compatibility total");
    var single = Create(Product("BR-SINGLE", [Assignment(kurunegala, 5)])).Id;
    Check((await Assignments(single)).Count == 1, "one product can belong to one branch");
    Check(Update(single, Product("BR-SINGLE", [Assignment(kurunegala, 5), Assignment(kandy, 2)]))!.StockQuantity == 7
        && (await Assignments(single)).Count == 2, "the existing product edit API can add branch assignments atomically");
    await Reject(() => Task.FromResult(Update(single, Product("BR-SINGLE-INVALID", [Assignment(kurunegala, 99), Assignment(int.MaxValue, 2)]))),
        400, "invalid product-edit assignments reject the whole update");
    await using (var db = new ApplicationDbContext(options))
        Check((await db.Products.FindAsync(single))!.SKU == "BR-SINGLE" && await Stock(single) == 7,
            "a failed product edit preserves metadata and all branch inventory");
    await Reject(() => Add(productId, Assignment(kurunegala, 10)), 409, "duplicate assignment POST is rejected");
    await Reject(() => Task.FromResult(Create(Product("BR-DUP", [Assignment(kurunegala, 1), Assignment(kurunegala, 2)]))), 400, "duplicate branches in product creation are rejected");
    await Reject(() => Task.FromResult(Create(Product("BR-BAD", [Assignment(kurunegala, 1), Assignment(int.MaxValue, 2)]))), 400, "invalid branches roll back product creation");
    await using (var db = new ApplicationDbContext(options))
        Check(!await db.Products.AnyAsync(p => p.SKU == "BR-DUP" || p.SKU == "BR-BAD"), "failed creates leave no product or partial assignments");
    await Patch(productId, kurunegala, new UpdateBranchProductRequest { StockQuantity = 18 });
    await Reject(() => Patch(productId, kurunegala, new UpdateBranchProductRequest { StockQuantity = -1 }), 400, "negative branch stock is rejected");
    assigned = await Assignments(productId);
    Check(assigned.Single(b => b.BranchId == colombo).StockQuantity == 15 && assigned.Single(b => b.BranchId == kandy).StockQuantity == 8
        && await Stock(productId) == 41, "one branch stock edit leaves all other branches untouched and refreshes the aggregate");
    await Reject(() => Task.FromResult(Update(productId, Product("BR-MULTI", null, stock: 999))), 409, "global stock cannot independently overwrite branch-managed inventory");
    await Patch(productId, colombo, new UpdateBranchProductRequest { IsAvailable = false });
    Check((await PublicAssignments(productId)).All(b => b.BranchId != colombo), "public product-branch lists hide unavailable assignments");
    await BranchSave(kandy, Branch("Kandy", "KAN", active: false, delivery: false));
    Check((await PublicAssignments(productId)).All(b => b.BranchId != kandy), "public branch inventory hides inactive branches");
    await Reject(() => Buy(productId, kandy, pickup: true), 409, "checkout rejects inactive branches");
    await BranchSave(kandy, Branch("Kandy", "KAN", delivery: false));
    await Reject(() => Buy(productId, kandy), 409, "branch-level home delivery disablement is enforced");
    await Reject(() => Buy(productId, null), 400, "converted products require an explicit fulfillment branch");
    await Reject(() => Buy(productId, colombo), 409, "unavailable branch products cannot be purchased");
    await Patch(productId, colombo, new UpdateBranchProductRequest { IsAvailable = true, AllowHomeDelivery = false });
    await Reject(() => Buy(productId, colombo), 409, "assignment-level home delivery disablement is enforced");
    await Patch(productId, colombo, new UpdateBranchProductRequest { AllowHomeDelivery = true, AllowPickup = false });
    await Reject(() => Buy(productId, colombo, pickup: true), 409, "assignment-level pickup disablement is enforced");
    await BranchSave(colombo, Branch("Colombo", "COL", pickup: false));
    await Patch(productId, colombo, new UpdateBranchProductRequest { AllowPickup = true });
    await Reject(() => Buy(productId, colombo, pickup: true), 409, "branch-level pickup disablement is enforced");
    await BranchSave(colombo, Branch("Colombo", "COL"));
    await Reject(() => Buy(productId, kurunegala, requested: DateTime.UtcNow.AddMinutes(10)), 400, "delivery dates respect selected branch preparation time");
    await Reject(() => Buy(productId, kurunegala, pickup: true, requested: DateTime.UtcNow.AddMinutes(10)), 400, "pickup dates respect selected branch preparation time");
    await using (var db = new ApplicationDbContext(options))
    {
        var result = await DeliveryOptions(db).GetOptionsAsync(user, productId, null, kurunegala);
        Check(result.Options.All(o => o.EarliestDeliveryAt >= DateTime.UtcNow.AddHours(1.9)), "customer delivery options include branch preparation time");
        Check((await DeliveryOptions(db).GetOptionsAsync(user, productId, null)).Options.Count == 0, "delivery options request branch selection for converted products");
        Check(new ProductService(db, TimeProvider.System).GetAll(kandy).Any(p => p.Id == productId), "catalog can be filtered by branch availability");
    }

    var bought = await Buy(productId, kurunegala, requested: DateTime.UtcNow.AddDays(2));
    assigned = await Assignments(productId);
    Check(bought.BranchId == kurunegala && bought.Items.Single().BranchProductId == assigned.Single(b => b.BranchId == kurunegala).Id,
        "orders and items retain the selected fulfillment branch and inventory source");
    Check(assigned.Single(b => b.BranchId == kurunegala).StockQuantity == 18 && assigned.Single(b => b.BranchId == kurunegala).ReservedQuantity == 1
        && assigned.Single(b => b.BranchId == colombo).ReservedQuantity == 0 && await Stock(productId) == 40,
        "checkout reserves only the selected branch and derives available stock");
    await Reject(() => Remove(productId, kurunegala), 409, "assignments referenced by pending orders cannot be removed");
    await BranchSave(kurunegala, Branch("Renamed branch", "KUR", addressText: "New location"));
    await using (var db = new ApplicationDbContext(options))
    {
        var historical = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == bought.Id);
        Check(historical.BranchName == "Kurunegala" && historical.BranchAddress == "Kurunegala street", "later branch edits cannot change order branch snapshots");
        await Orders(db).CancelAsync(bought.Id, user);
        await Orders(db).CancelAsync(bought.Id, user);
    }
    Check((await Assignments(productId)).Single(b => b.BranchId == kurunegala).ReservedQuantity == 0 && await Stock(productId) == 41,
        "cancellation releases the reservation once without changing another branch");
    await Reject(() => Remove(productId, kurunegala), 409, "historical cancelled orders still protect their assignment");

    var pickupOrder = await Buy(productId, kandy, pickup: true);
    Check(pickupOrder.DeliveryFee == 0 && pickupOrder.TotalAmount == 100 && pickupOrder.Fulfillment == "Pickup", "Store Pickup has a server-calculated zero fee");
    await using (var db = new ApplicationDbContext(options))
    {
        Check(!await db.Deliveries.AnyAsync(d => d.OrderId == pickupOrder.Id)
            && (await db.Addresses.FindAsync(pickupOrder.AddressId))!.AddressLine1 == "Kandy street", "pickup uses the selected branch address and creates no delivery");
        await Reject(() => new DeliveryService(db, DeliveryOptions(db)).CreateAsync(new CreateDeliveryRequest { OrderId = pickupOrder.Id }), 409,
            "pickup cannot be dispatched through the delivery API");
    }
    await using (var db = new ApplicationDbContext(options))
    {
        var orders = Orders(db);
        foreach (var status in new[] { "Confirmed", "Preparing", "Ready" }) await orders.UpdateStatusAsync(pickupOrder.Id, status);
        await Reject(() => orders.UpdateStatusAsync(pickupOrder.Id, "Delivered"), 409, "pickup completion still requires verified payment or COD");
    }
    await using (var db = new ApplicationDbContext(options))
    {
        await new PaymentService(db).SelectCodAsync(pickupOrder.Id, user);
        await Orders(db).UpdateStatusAsync(pickupOrder.Id, "Delivered");
        await Orders(db).UpdateStatusAsync(pickupOrder.Id, "Delivered");
    }
    Check((await Assignments(productId)).Single(b => b.BranchId == kandy).StockQuantity == 7
        && (await Assignments(productId)).Single(b => b.BranchId == kandy).ReservedQuantity == 0, "pickup completion consumes physical stock and settles reservations once");

    var deliveryOrder = await Buy(productId, colombo);
    await using (var db = new ApplicationDbContext(options))
    {
        var payments = new PaymentService(db);
        var bankRequest = new TheSecret.Models.DTOs.Payments.InitiatePaymentRequest { OrderId = deliveryOrder.Id, PaymentMethod = "BankTransfer" };
        var bank = await payments.InitiateAsync(user, bankRequest);
        Check(bank.Method == "BankTransfer" && bank.Status == "Pending" && bank.Amount == deliveryOrder.TotalAmount,
            "bank transfer records a pending intent using the server order total");
        var retry = await payments.InitiateAsync(user, bankRequest);
        Check(retry.PaymentId == bank.PaymentId, "bank transfer retries reuse the pending payment");
        var ownOrder = await Orders(db).GetByIdAsync(deliveryOrder.Id, user);
        Check(ownOrder is not null && ownOrder.Items.Count > 0 && ownOrder.TotalAmount == deliveryOrder.TotalAmount
            && ownOrder.BranchName == deliveryOrder.BranchName, "customer details retain order item, total and branch snapshots");
        Check(await Orders(db).GetByIdAsync(deliveryOrder.Id, other) is null, "another customer cannot read order details");
        var myOrders = await Orders(db).GetMyOrdersAsync(user);
        Check(myOrders.Any(o => o.Id == deliveryOrder.Id) && myOrders.All(o => o.UserId == user), "customer order list contains only that customer's orders");
        Check(await payments.GetByOrderAsync(deliveryOrder.Id, other) is null, "another customer cannot read order payment");
        var tracking = new DeliveryService(db, DeliveryOptions(db));
        Check(await tracking.GetByOrderIdAsync(deliveryOrder.Id, user) is not null
            && await tracking.GetByOrderIdAsync(deliveryOrder.Id, other) is null, "delivery tracking is scoped to the order customer");
        var addresses = new AddressService(db);
        Check(await addresses.GetByIdAsync(deliveryOrder.AddressId, user) is not null
            && await addresses.GetByIdAsync(deliveryOrder.AddressId, other) is null, "order recipient snapshot lookup enforces customer ownership");
        Check(Attribute.IsDefined(typeof(OrdersController), typeof(AuthorizeAttribute))
            && Attribute.IsDefined(typeof(DeliveriesController), typeof(AuthorizeAttribute))
            && Attribute.IsDefined(typeof(PaymentsController), typeof(AuthorizeAttribute))
            && Attribute.IsDefined(typeof(AddressesController), typeof(AuthorizeAttribute)), "all customer order detail endpoints require authentication");
        await Reject(() => payments.InitiateAsync(user, new TheSecret.Models.DTOs.Payments.InitiatePaymentRequest { OrderId = deliveryOrder.Id, PaymentMethod = "Card" }), 400,
            "card payment initiation is disabled until a gateway is integrated");
        Check(await db.Payments.CountAsync(p => p.OrderId == deliveryOrder.Id && p.Status == "Pending") == 1,
            "changing payment method keeps only one active pending payment");
    }
    await using (var db = new ApplicationDbContext(options))
    {
        foreach (var status in new[] { "Confirmed", "Preparing", "Ready" }) await Orders(db).UpdateStatusAsync(deliveryOrder.Id, status);
        await new PaymentService(db).SelectCodAsync(deliveryOrder.Id, user);
        var delivery = await db.Deliveries.SingleAsync(d => d.OrderId == deliveryOrder.Id);
        var service = new DeliveryService(db, DeliveryOptions(db));
        await service.AssignAsync(delivery.Id, new AssignDeliveryRequest { RiderName = "Rider", RiderPhone = "0771234567" });
        foreach (var status in new[] { "PickedUp", "OutForDelivery", "Delivered" }) await service.UpdateStatusAsync(delivery.Id, status);
        await service.UpdateStatusAsync(delivery.Id, "Delivered");
        Check(await db.Payments.AnyAsync(p => p.OrderId == deliveryOrder.Id && p.Method == "COD" && p.Status == "Pending"), "COD stays pending until cash collection is confirmed");
    }
    Check((await Assignments(productId)).Single(b => b.BranchId == colombo).StockQuantity == 14
        && (await Assignments(productId)).Single(b => b.BranchId == colombo).ReservedQuantity == 0, "delivery completion settles selected branch inventory once");

    var removable = Create(Product("BR-REMOVE", [Assignment(colombo, 1)])).Id;
    await Add(removable, Assignment(kandy, 2));
    Check((await Assignments(removable)).Count == 2, "an existing product can be added to another branch");
    await Remove(removable, colombo); await Remove(removable, kandy);
    Check(await Stock(removable) == 0, "removing unreferenced assignments refreshes aggregate stock");
    await Reject(() => Buy(removable, null), 400, "removing all branches does not re-enable global-stock checkout");

    await using (var db = new ApplicationDbContext(options))
    {
        await new CartService(db).AddItemAsync(user, new AddCartItemRequest { ProductId = productId, Quantity = 1 });
        await new CartService(db).AddItemAsync(user, new AddCartItemRequest { ProductId = single, Quantity = 1 });
        var eligible = await new BranchService(db, TimeProvider.System).GetEligibleAsync(user, null, false);
        Check(eligible.Count == 1 && eligible[0].Id == kurunegala, "customer cart branches are the intersection across all products");
    }
    await Reject(() => CartBuy(colombo, [productId, single]), 409, "a mixed cart cannot reserve products from different branches");
    await using (var db = new ApplicationDbContext(options))
        Check(await db.CartItems.CountAsync() == 2 && await db.BranchProducts.Where(b => b.ProductId == single).AllAsync(b => b.ReservedQuantity == 0),
            "failed mixed-branch checkout preserves cart and reservations");
    var cartOrder = await CartBuy(kurunegala, [productId, single]);
    Check(cartOrder.BranchId == kurunegala && cartOrder.Items.Count == 2 && cartOrder.Items.All(i => i.BranchProductId.HasValue),
        "a complete cart can be fulfilled by one common branch");
    await using (var db = new ApplicationDbContext(options))
    {
        await Orders(db).CancelAsync(cartOrder.Id, user);
        await new CartService(db).AddItemAsync(user, new AddCartItemRequest { ProductId = single, Quantity = 1 });
        var legacyRouteOrder = await Orders(db).CreateAsync(user, new CreateOrderRequest { AddressId = address, BranchId = kurunegala });
        Check(legacyRouteOrder.BranchId == kurunegala && legacyRouteOrder.Items.Single().BranchProductId.HasValue,
            "the existing cart-order service also uses branch inventory");
        await Orders(db).CancelAsync(legacyRouteOrder.Id, user);
    }

    var scarce = Create(Product("BR-SCARCE", [Assignment(colombo, 1)])).Id;
    var outcomes = await Task.WhenAll(TryBuy(scarce, user, address), TryBuy(scarce, other, otherAddress));
    Check(outcomes.Count(x => x) == 1, "concurrent customers cannot oversell the last branch unit");
    var scarceStock = (await Assignments(scarce)).Single();
    Check(scarceStock.ReservedQuantity == 1 && scarceStock.AvailableStockQuantity == 0 && await Stock(scarce) == 0,
        "the last unit is reserved once with a consistent compatibility total");
    await Reject(() => Buy(scarce, colombo), 409, "out-of-stock branch purchases are rejected");
    await using (var db = new ApplicationDbContext(options))
    {
        var rows = await new BranchService(db, TimeProvider.System).GetProductBranchesAsync(scarce);
        Check(rows.Count == 0, "public inventory hides fully reserved products");
        var catalog = new ProductsController(new ProductService(db, TimeProvider.System), db) { ControllerContext = Context(user) };
        Check((await Task.FromResult(catalog.GetProduct(scarce))) is NotFoundResult, "public product detail excludes products without fulfillable stock");
        var controller = new CartController(new CartService(db), db) { ControllerContext = Context(user) };
        await new CartService(db).AddItemAsync(user, new AddCartItemRequest { ProductId = single, Quantity = 1 });
        var cart = (TheSecret.Models.DTOs.Cart.CartResponse)((OkObjectResult)await controller.Get(colombo)).Value!;
        Check(!cart.Items.Single().IsAvailable, "cart availability honors a selected branch");
    }
    Check(typeof(AdminBranchesController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single().Roles == "Admin"
        && typeof(AdminProductBranchesController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single().Roles == "Admin",
        "all branch and inventory mutations require Admin authorization");
    var auto1 = await BranchSave(null, new BranchRequest { Name = "Kurunegala North", District = "kurunegala", City = "Mawathagama", Address = "North street" });
    var auto2 = await BranchSave(null, new BranchRequest { Name = "Kurunegala South", District = "Kurunegala", City = "Polgahawela", Address = "South street" });
    Check(auto1.Code == "KU" && auto2.Code == "KU-2" && auto1.District == "Kurunegala",
        "district is normalized and omitted branch codes generate KU then KU-2");
    await Reject(() => BranchSave(null, new BranchRequest { Name = "Invalid", City = "Town", Address = "Road", District = "Unknown district" }),
        400, "invalid district is rejected");
    Console.WriteLine($"Passed {checks} branch checks against an isolated disposable database.");
}
finally
{
    if (!name.StartsWith("TheSecret_Branches_")) throw new InvalidOperationException("Unexpected test database.");
    await using var cleanup = new ApplicationDbContext(options); await cleanup.Database.EnsureDeletedAsync();
}

BranchRequest Branch(string name, string code, bool active = true, bool pickup = true, bool delivery = true, string? addressText = null) => new() {
    Name = name, Code = code, City = name, Address = addressText ?? name + " street", IsActive = active, AllowPickup = pickup, AllowDelivery = delivery
};
BranchProductRequest Assignment(int branchId, int stock, int preparation = 0, bool delivery = true) => new() {
    BranchId = branchId, StockQuantity = stock, PreparationHours = preparation, AllowHomeDelivery = delivery
};
ProductRequest Product(string sku, List<BranchProductRequest>? branches, int? stock = null) => new() {
    Name = sku, SKU = sku, Price = 100, CategoryId = category, StockQuantity = stock, Branches = branches
};
ProductResponse Create(ProductRequest request) { using var db = new ApplicationDbContext(options); return new ProductService(db, TimeProvider.System).Create(request); }
ProductResponse? Update(int id, ProductRequest request) { using var db = new ApplicationDbContext(options); return new ProductService(db, TimeProvider.System).Update(id, request); }
async Task<Branch> BranchSave(int? id, BranchRequest request) { await using var db = new ApplicationDbContext(options); return await new BranchService(db, TimeProvider.System).SaveAsync(id, request); }
async Task<IReadOnlyList<BranchProductResponse>> Assignments(int id) { await using var db = new ApplicationDbContext(options); return await new BranchService(db, TimeProvider.System).GetProductBranchesAsync(id, true); }
async Task<IReadOnlyList<BranchProductResponse>> PublicAssignments(int id) { await using var db = new ApplicationDbContext(options); return await new BranchService(db, TimeProvider.System).GetProductBranchesAsync(id); }
async Task<int> Stock(int id) { await using var db = new ApplicationDbContext(options); return (await db.Products.FindAsync(id))!.StockQuantity; }
async Task<BranchProductResponse> Patch(int id, int branchId, UpdateBranchProductRequest request) { await using var db = new ApplicationDbContext(options); return await new BranchService(db, TimeProvider.System).UpdateProductBranchAsync(id, branchId, request); }
async Task<IReadOnlyList<BranchProductResponse>> Add(int id, BranchProductRequest request) { await using var db = new ApplicationDbContext(options); return await new BranchService(db, TimeProvider.System).SetProductBranchesAsync(id, [request], false); }
async Task<bool> Remove(int id, int branchId) { await using var db = new ApplicationDbContext(options); await new BranchService(db, TimeProvider.System).RemoveProductBranchAsync(id, branchId); return true; }
DeliveryOptionsService DeliveryOptions(ApplicationDbContext db) => new(db, TimeProvider.System, Options.Create(new DeliverySchedulingSettings()));
OrderService Orders(ApplicationDbContext db) => new(db, new CouponService(db, new TestAuth(), TimeProvider.System), DeliveryOptions(db));
ControllerContext Context(int customer) => new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, customer.ToString())], "Fixture")) } };
async Task<Order> Buy(int product, int? branch, bool pickup = false, DateTime? requested = null, int? customer = null, int? dest = null) {
    await using var db = new ApplicationDbContext(options);
    var result = await new CheckoutController(db, new AuthSession(), DeliveryOptions(db)) { ControllerContext = Context(customer ?? user) }
        .PlaceOrder(new CheckoutRequest { RequestId = Guid.NewGuid(), ProductId = product, BranchId = branch, Quantity = 1,
            AddressId = dest ?? address, Fulfillment = pickup ? "Pickup" : "Self", PickupLocationId = pickup && branch.HasValue ? $"branch-{branch}" : null,
            RecipientName = "Fixture", PhoneNumber = "0771234567", ExpectedTotal = pickup ? 100 : 125,
            RequestedDeliveryAt = requested });
    return (Order)((ObjectResult)result).Value!;
}
async Task<Order> CartBuy(int branch, int[] ids) {
    await using var db = new ApplicationDbContext(options);
    var result = await new CheckoutController(db, new AuthSession(), DeliveryOptions(db)) { ControllerContext = Context(user) }
        .PlaceOrder(new CheckoutRequest { RequestId = Guid.NewGuid(), BranchId = branch, FromCart = true,
            CartItems = ids.Select(id => new CheckoutCartItem { ProductId = id, Quantity = 1 }).ToList(), AddressId = address,
            RecipientName = "Fixture", PhoneNumber = "0771234567", ExpectedTotal = ids.Length * 100 + 25 });
    return (Order)((ObjectResult)result).Value!;
}
async Task<bool> TryBuy(int id, int customer, int dest) { try { await Buy(id, colombo, customer: customer, dest: dest); return true; } catch (ApiException error) when (error.StatusCode == 409) { return false; } }
async Task Reject<T>(Func<Task<T>> action, int status, string label) {
    try { await action(); throw new Exception("Expected rejection: " + label); }
    catch (ApiException error) { Check(error.StatusCode == status, label); }
}
void Check(bool condition, string label) { if (!condition) throw new Exception("FAIL " + label); checks++; Console.WriteLine("PASS " + label); }
sealed class TestAuth : IAuthService {
    public string SessionVersion => "fixture";
    public UserResponse? Register(RegisterRequest request) => throw new NotSupportedException();
    public UserResponse? Login(LoginRequest request) => throw new NotSupportedException();
    public UserResponse? GetById(int id) => null;
}
