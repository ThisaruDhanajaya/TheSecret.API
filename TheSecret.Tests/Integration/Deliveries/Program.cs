using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Checkout;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Models.DTOs.Orders;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

var name = "TheSecret_Delivery_" + Guid.NewGuid().ToString("N");
var dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(
    $@"Server=(localdb)\MSSQLLocalDB;Database={name};Trusted_Connection=True;TrustServerCertificate=True").Options;
var clock = new FixedClock(new DateTimeOffset(2030, 1, 4, 2, 30, 0, TimeSpan.Zero)); // Friday, 08:00 Colombo
var checks = 0;
int user = 0, address = 0, cake = 0, flower = 0, cakeCategory = 0, flowerCategory = 0, subId = 0, typeId = 0;
try
{
    await using var db = new ApplicationDbContext(dbOptions);
    // Upgrade an existing populated schema, rather than only testing a fresh database.
    await db.GetService<IMigrator>().MigrateAsync("20261113081030_AddWishlistTable");
    await db.Database.ExecuteSqlRawAsync("""
        INSERT INTO Users (FullName,Email,PasswordHash,Role,IsActive,CreatedAt) VALUES ('Delivery fixture','delivery@example.test','fixture','Customer',1,SYSUTCDATETIME());
        INSERT INTO Addresses (UserId,RecipientName,PhoneNumber,AddressLine1,City,District,IsDefault) SELECT Id,'Fixture','0771234567','Street','City','District',1 FROM Users;
        INSERT INTO Orders (UserId,SessionVersion,AddressId,CreatedAt,Status,PaymentStatus,Subtotal,DeliveryFee,DiscountAmount,TotalAmount,RequestedDeliveryAt)
          SELECT u.Id,'',a.Id,SYSUTCDATETIME(),'Pending','Pending',100,0,0,100,'2030-01-05T04:30:00' FROM Users u JOIN Addresses a ON a.UserId=u.Id;
        INSERT INTO Deliveries (OrderId,DeliveryMethod,Status,DeliveryFee,ScheduledAt,CreatedAt)
          SELECT Id,'Outsourced','Pending',0,RequestedDeliveryAt,SYSUTCDATETIME() FROM Orders;
        INSERT INTO Orders (UserId,SessionVersion,AddressId,CreatedAt,Status,PaymentStatus,Subtotal,DeliveryFee,DiscountAmount,TotalAmount)
          SELECT u.Id,'',a.Id,SYSUTCDATETIME(),'Pending','Pending',100,0,0,100 FROM Users u JOIN Addresses a ON a.UserId=u.Id;
        """);
    await db.Database.MigrateAsync();
    var legacy = await db.Orders.SingleAsync(o => o.RequestedDeliveryAt != null);
    Check(legacy.DeliveryOption == "Scheduled" && legacy.RequestedDeliveryAt == Utc(5, 10), "migration preserves existing scheduled orders and timestamps");
    Check(await db.Orders.AnyAsync(o => o.RequestedDeliveryAt == null && o.DeliveryOption == "Standard"), "migration backfills unscheduled existing orders as Standard");
    var legacyTime = Utc(5, 10);
    Check(await db.Deliveries.AnyAsync(d => d.OrderId == legacy.Id && d.DeliveryMethod == "Outsourced" && d.ScheduledAt == legacyTime), "migration preserves existing Outsourced deliveries");
    user = legacy.UserId; address = legacy.AddressId;
    var categories = new[] { new Category { Name = "Cakes", Slug = "cakes" }, new Category { Name = "Flowers", Slug = "flowers" } };
    db.Categories.AddRange(categories); await db.SaveChangesAsync();
    cakeCategory = categories[0].Id; flowerCategory = categories[1].Id;
    var sub = new SubCategory { CategoryId = cakeCategory, Name = "Chocolate", Slug = "chocolate" };
    db.SubCategories.Add(sub); await db.SaveChangesAsync(); subId = sub.Id;
    var type = new ProductType { SubCategoryId = subId, Name = "Birthday", Slug = "birthday" };
    db.ProductTypes.Add(type); await db.SaveChangesAsync(); typeId = type.Id;
    var products = new[] {
        new Product { Name = "Cake", SKU = "DEL-CAKE", CategoryId = cakeCategory, SubCategoryId = subId, ProductTypeId = typeId, Price = 100, StockQuantity = 30 },
        new Product { Name = "Flower", SKU = "DEL-FLOWER", CategoryId = flowerCategory, Price = 100, StockQuantity = 30 }
    };
    db.Products.AddRange(products);
    db.StoreSettings.Add(new StoreSetting { BaseDeliveryFee = 25, Address = "Store", IsPickupEnabled = true });
    await db.SaveChangesAsync(); cake = products[0].Id; flower = products[1].Id;
    db.Carts.Add(new Cart { UserId = user, Items = [new CartItem { ProductId = cake, Quantity = 1 }, new CartItem { ProductId = flower, Quantity = 1 }] });
    await db.SaveChangesAsync();
    var service = Scheduling(db);
    var defaults = await service.GetOptionsAsync(user, cake, null);
    Check(defaults.Options.Select(o => o.Option).SequenceEqual(new[] { "Standard", "SameDay", "Scheduled", "Surprise" }), "Cakes offer all four delivery options by default");
    foreach (var (categoryName, sameDay) in new[] { ("Flowers", true), ("Chocolates", false), ("Personalized Gifts", false), ("Gift Boxes", true) })
    {
        var classification = await db.Categories.SingleOrDefaultAsync(c => c.Name == categoryName);
        if (classification is null) { classification = new Category { Name = categoryName, Slug = categoryName.ToLowerInvariant().Replace(' ', '-') }; db.Categories.Add(classification); await db.SaveChangesAsync(); }
        var policy = (await service.GetPolicyAsync("categories", classification.Id)).Policy;
        Check(policy.StandardEnabled && policy.ScheduledEnabled && policy.SurpriseEnabled && policy.SameDayEnabled == sameDay,
            categoryName + " matches requested default delivery options");
    }
    Check(await service.ValidateAsync([products[0]], null, null) is null, "legacy Standard keeps an optional schedule");
    Check(await service.ValidateAsync([products[0]], null, Utc(5, 10).AddMinutes(13)) == Utc(5, 10).AddMinutes(13), "legacy continuous scheduled timestamps remain valid");

    await service.SavePolicyAsync("categories", cakeCategory, new DeliveryPolicyRequest {
        SameDayEnabled = true, SurpriseEnabled = true, StandardMinDeliveryDays = 2, StandardMaxDeliveryDays = 4,
        WindowStartMinute = 540, WindowEndMinute = 1020, SlotMinutes = 60
    });
    var ranged = await service.GetProductOptionsAsync([products[0]], new DateOnly(2030, 1, 6));
    var standardRange = ranged.Options.Single(o => o.Option == "Standard");
    Check(standardRange.MinimumDeliveryDays == 2 && standardRange.MaximumDeliveryDays == 4
        && standardRange.DeliveryDateFrom == new DateOnly(2030, 1, 6) && standardRange.DeliveryDateTo == new DateOnly(2030, 1, 8),
        "Standard exposes configured day limits and real delivery dates");
    await Reject(() => service.ValidateAsync([products[0]], "Standard", Utc(5, 10)), 400, "Standard dates before the configured range are rejected");
    await Reject(() => service.ValidateAsync([products[0]], "Standard", Utc(9, 10)), 400, "Standard dates after the configured range are rejected");
    Check(await service.ValidateAsync([products[0]], "Standard", Utc(6, 10)) == Utc(6, 10), "Standard accepts dates inside its configured range");
    await service.SavePolicyAsync("categories", flowerCategory, new DeliveryPolicyRequest { StandardMinDeliveryDays = 3, StandardMaxDeliveryDays = 5 });
    var mixedRange = (await service.GetProductOptionsAsync(products, null)).Options.Single(o => o.Option == "Standard");
    Check(mixedRange.MinimumDeliveryDays == 3 && mixedRange.MaximumDeliveryDays == 4, "mixed carts use the common Standard delivery range");
    var branchTimes = await service.GetProductOptionsAsync([products[0]], new DateOnly(2030, 1, 6), branchPolicy: new DeliveryPolicy {
        SameDayEnabled = true, SurpriseEnabled = true, WindowStartMinute = 600, WindowEndMinute = 840, SlotMinutes = 30
    });
    Check(branchTimes.Options.Single(o => o.Option == "Scheduled").AvailableSlots.All(t => t >= Utc(6, 10) && t < Utc(6, 14)),
        "category and branch delivery windows are combined in customer slots");
    await Reject(() => service.SavePolicyAsync("categories", cakeCategory, new DeliveryPolicyRequest { StandardMinDeliveryDays = 5, StandardMaxDeliveryDays = 2 }),
        400, "reversed Standard delivery day limits are rejected");
    await service.DeletePolicyAsync("categories", cakeCategory);
    await service.DeletePolicyAsync("categories", flowerCategory);

    await service.SavePolicyAsync("categories", cakeCategory, Policy(sameDay: true, surprise: true));
    var inherited = await service.GetPolicyAsync("product-types", typeId);
    Check(!inherited.HasOverride && inherited.InheritedFrom == "categories", "product types inherit main category settings");
    var options = await service.GetOptionsAsync(user, cake, new DateOnly(2030, 1, 4));
    Check(options.Options.Count == 4 && options.Options.All(o => o.EarliestDeliveryAt == Utc(4, 10)), "all enabled options respect preparation hours");
    Check(options.TimeZoneId == "Asia/Colombo" && options.Options[0].AvailableSlots.First() == Utc(4, 10), "local windows return UTC slots");
    await Reject(() => service.ValidateAsync([products[0]], "Scheduled", Utc(4, 9)), 400, "preparation time cannot be bypassed");
    await Reject(() => service.ValidateAsync([products[0]], "Scheduled", Utc(5, 10).AddMinutes(1)), 400, "unaligned slots are rejected");
    await Reject(() => service.ValidateAsync([products[0]], "Scheduled", Utc(5, 10).AddSeconds(1)), 400, "slot seconds cannot be bypassed");
    await Reject(() => service.ValidateAsync([products[0]], "Scheduled", Utc(5, 18)), 400, "window end is excluded");
    Check(await service.ValidateAsync([products[0]], "SameDay", Utc(5, 10)) == Utc(5, 10), "Same-Day accepts the customer's selected future date");
    await Reject(() => service.ValidateAsync([products[0]], "Scheduled", Utc(3, 10)), 400, "past dates are rejected");
    await Reject(() => service.ValidateAsync([products[0]], "Scheduled", Utc(5, 10).AddDays(181)), 400, "dates beyond the booking horizon are rejected");
    await Reject(() => service.ValidateAsync([products[0]], "Scheduled", DateTime.SpecifyKind(Utc(5, 10), DateTimeKind.Unspecified)), 400, "ambiguous timestamp input is rejected");
    await Reject(() => service.ValidateAsync([products[0]], "Surprise", null), 400, "Surprise requires a time slot");
    await Reject(() => service.ValidateAsync([products[0]], "Express", null), 400, "unknown delivery options are rejected in the service");

    await service.SavePolicyAsync("subcategories", subId, Policy(standard: false));
    Check((await service.GetPolicyAsync("product-types", typeId)).InheritedFrom == "subcategories", "subcategory override takes precedence");
    await Reject(() => service.ValidateAsync([products[0]], "Standard", null), 409, "disabled Standard cannot be selected");
    await service.SavePolicyAsync("product-types", typeId, Policy(surprise: true));
    Check((await service.GetPolicyAsync("product-types", typeId)).HasOverride, "product type override takes precedence");
    await service.DeletePolicyAsync("product-types", typeId);
    await service.DeletePolicyAsync("subcategories", subId);
    Check((await service.GetPolicyAsync("product-types", typeId)).InheritedFrom == "categories", "deleting overrides restores inheritance");

    await service.SavePolicyAsync("categories", flowerCategory, Policy(standard: false));
    var mixed = await service.GetOptionsAsync(user, null, new DateOnly(2030, 1, 5));
    Check(mixed.Options.Count == 1 && mixed.Options[0].Option == "Scheduled", "mixed cart intersects allowed options");
    await service.SavePolicyAsync("categories", flowerCategory, Policy(standard: false, scheduled: false));
    mixed = await service.GetOptionsAsync(user, null, null);
    Check(mixed.Options.Count == 0 && mixed.Message!.Contains("every product"), "unsupported mixed cart gets a clear response");
    await Reject(() => service.ValidateAsync(products, "Scheduled", Utc(5, 10)), 409, "unsupported mixed checkout cannot bypass options");
    await service.SavePolicyAsync("categories", flowerCategory, Policy(start: 18 * 60, end: 20 * 60));
    Check((await service.GetOptionsAsync(user, null, null)).Options.Count == 0, "disjoint delivery windows cannot be combined");
    await service.SavePolicyAsync("categories", flowerCategory, Policy(days: 1 << (int)DayOfWeek.Sunday));
    await Reject(() => service.ValidateAsync(products, "Scheduled", Utc(5, 10)), 400, "closed weekdays are rejected");
    var sunday = await service.GetOptionsAsync(user, null, new DateOnly(2030, 1, 6));
    Check(sunday.Options.Count == 2 && sunday.Options.All(o => o.AvailableSlots.Count > 0), "common open weekdays offer slots");
    await service.SavePolicyAsync("categories", flowerCategory, Policy());
    await Reject(() => service.SavePolicyAsync("categories", cakeCategory, new DeliveryPolicyRequest { SlotMinutes = 0 }), 400, "invalid admin configuration is rejected");
    await Reject(() => service.SavePolicyAsync("categories", cakeCategory, new DeliveryPolicyRequest { WindowStartMinute = 600, WindowEndMinute = 500 }), 400, "inverted admin windows are rejected");
    await Reject(() => service.GetPolicyAsync("categories", int.MaxValue), 404, "missing settings targets return 404");

    await service.SavePolicyAsync("categories", cakeCategory, Policy(available: false));
    await Reject(() => Buy("Standard"), 409, "buy-now enforces disabled category delivery");
    await Reject(() => CartCheckout("Standard"), 409, "checkout cart enforces disabled category delivery");
    await Reject(() => CartOrder(null), 409, "legacy order endpoint enforces disabled category delivery even without an option");
    await using (var verify = new ApplicationDbContext(dbOptions))
        Check(await verify.Orders.CountAsync() == 2 && await verify.CartItems.CountAsync() == 2
            && await verify.Products.AllAsync(p => p.StockQuantity == 30), "rejected orders roll back stock and preserve carts");
    await service.SavePolicyAsync("categories", cakeCategory, Policy(sameDay: true, surprise: true));
    var bought = await Buy("Surprise", Utc(5, 10));
    await using (var verify = new ApplicationDbContext(dbOptions))
    {
        var delivery = await verify.Deliveries.SingleAsync(d => d.OrderId == bought.Id);
        Check(bought.DeliveryOption == "Surprise" && bought.RequestedDeliveryAt == Utc(5, 10) && delivery.ScheduledAt == bought.RequestedDeliveryAt,
            "checkout persists the option and reuses both scheduling fields");
        Check(bought.DeliveryFee == 25 && bought.TotalAmount == 125 && delivery.DeliveryMethod == "Own", "pricing and Own dispatch are preserved");
    }
    var cartOrder = await CartOrder("Scheduled", Utc(5, 10));
    await using (var verify = new ApplicationDbContext(dbOptions))
        Check(!await verify.CartItems.AnyAsync() && cartOrder.Items.Count == 2 && cartOrder.DeliveryOption == "Scheduled", "legacy order endpoint clears cart only on successful validated order");
    await service.SavePolicyAsync("categories", cakeCategory, Policy(available: false));
    await using (var context = new ApplicationDbContext(dbOptions))
    {
        var orders = new OrderService(context, new CouponService(context, new TestAuth(), clock), Scheduling(context));
        foreach (var status in new[] { "Confirmed", "Preparing", "Ready" }) await orders.UpdateStatusAsync(cartOrder.Id, status);
        var generated = await context.Deliveries.SingleAsync(d => d.OrderId == cartOrder.Id);
        Check(generated.ScheduledAt == cartOrder.RequestedDeliveryAt, "Ready creates dispatch with the accepted delivery schedule");
        // Simulate a historical Ready order with missing tracking to exercise manual recovery.
        context.Deliveries.Remove(generated);
        await context.SaveChangesAsync();
    }
    await Reject(async () => {
        await using var context = new ApplicationDbContext(dbOptions);
        return await new DeliveryService(context, Scheduling(context)).CreateAsync(new CreateDeliveryRequest {
            OrderId = cartOrder.Id, ScheduledAt = Utc(6, 10), DeliveryMethod = "Own"
        });
    }, 409, "admin rescheduling is validated against current delivery settings");
    await using (var context = new ApplicationDbContext(dbOptions))
    {
        var deliveryService = new DeliveryService(context, Scheduling(context));
        var delivery = await deliveryService.CreateAsync(new CreateDeliveryRequest { OrderId = cartOrder.Id, DeliveryMethod = "External" });
        Check(delivery.DeliveryMethod == "External" && delivery.ScheduledAt == Utc(5, 10), "accepted orders retain their promise after settings change; External is supported");
    }
    await using (var context = new ApplicationDbContext(dbOptions))
    {
        var orders = new OrderService(context, new CouponService(context, new TestAuth(), clock), Scheduling(context));
        foreach (var status in new[] { "Confirmed", "Preparing", "Ready" }) await orders.UpdateStatusAsync(bought.Id, status);
        await new PaymentService(context).SelectCodAsync(bought.Id, user);
        var deliveries = new DeliveryService(context, Scheduling(context));
        var delivery = (await deliveries.GetByOrderIdAsync(bought.Id, user))!;
        Check(await deliveries.GetByOrderIdAsync(bought.Id, user + 1000) is null, "delivery tracking remains customer scoped");
        await deliveries.AssignAsync(delivery.Id, new AssignDeliveryRequest { RiderName = "Rider", RiderPhone = "0771234567" });
        var team = new DeliveryStaffService(context);
        var rider = await team.SaveAsync(null, new() { FullName = "Registered Rider", Phone = "0779876543", VehicleNumber = "ABC-1234" });
        await deliveries.AssignAsync(delivery.Id, new AssignDeliveryRequest { DeliveryStaffId = rider.Id });
        var assigned = await context.Deliveries.FindAsync(delivery.Id);
        Check(assigned!.DeliveryStaffId == rider.Id && assigned.RiderName == "Registered Rider" && assigned.RiderPhone == "0779876543",
            "registered staff assignment uses server contact details");
        await Reject(async () => { await team.DeleteAsync(rider.Id); return true; }, 409, "staff with active deliveries cannot be removed");
        await team.SaveAsync(rider.Id, new() { FullName = "Renamed Rider", Phone = "0779876543", IsActive = false });
        await Reject(() => deliveries.AssignAsync(delivery.Id, new AssignDeliveryRequest { DeliveryStaffId = rider.Id }), 400,
            "inactive staff cannot receive new assignments");
        Check(assigned.RiderName == "Registered Rider", "editing staff preserves accepted delivery contact snapshots");
        foreach (var status in new[] { "PickedUp", "OutForDelivery", "Delivered" }) await deliveries.UpdateStatusAsync(delivery.Id, status);
        await team.DeleteAsync(rider.Id);
        Check((await deliveries.GetByOrderIdAsync(bought.Id, user))!.DeliveryStaffId == rider.Id && !(await team.ListAsync()).Any(),
            "removing staff after completion preserves delivery history");
        Check((await context.Orders.FindAsync(bought.Id))!.Status == "Delivered" && await context.Payments.AnyAsync(p => p.OrderId == bought.Id && p.Status == "Pending"),
            "delivery completes while COD awaits cash collection confirmation after category delivery is disabled");
    }
    Check(typeof(AdminDeliverySettingsController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single().Roles == "Admin",
        "settings controller requires the Admin role");
    Check(typeof(DeliveryOptionsController).IsDefined(typeof(AuthorizeAttribute), true), "customer options require authentication");
    var registrations = new ServiceCollection();
    registrations.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(db.Database.GetConnectionString()));
    registrations.AddSingleton<TimeProvider>(clock);
    registrations.Configure<DeliverySchedulingSettings>(_ => { });
    registrations.AddScoped<IDeliveryOptionsService, DeliveryOptionsService>();
    registrations.AddScoped<IDeliveryService, DeliveryService>();
    registrations.AddScoped<ICouponService, CouponService>();
    registrations.AddSingleton<IAuthService, TestAuth>();
    registrations.AddScoped<IOrderService, OrderService>();
    using var provider = registrations.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    using var scope = provider.CreateScope();
    Check(scope.ServiceProvider.GetRequiredService<IOrderService>() is OrderService && scope.ServiceProvider.GetRequiredService<IDeliveryService>() is DeliveryService,
        "delivery and order dependencies resolve in scoped DI");
    Console.WriteLine($"Passed {checks} delivery checks against an isolated disposable database.");
}
finally
{
    if (!name.StartsWith("TheSecret_Delivery_")) throw new InvalidOperationException("Unexpected database name.");
    await using var cleanup = new ApplicationDbContext(dbOptions);
    await cleanup.Database.EnsureDeletedAsync();
}

DeliveryOptionsService Scheduling(ApplicationDbContext db) => new(db, clock, Options.Create(new DeliverySchedulingSettings()));
DateTime Utc(int day, int localHour) => new DateTime(2030, 1, day, localHour, 0, 0, DateTimeKind.Utc).AddMinutes(-330);
DeliveryPolicyRequest Policy(bool standard = true, bool scheduled = true, bool sameDay = false, bool surprise = false,
    bool available = true, int start = 8 * 60, int end = 18 * 60, int days = 127) => new() {
        StandardEnabled = standard, ScheduledEnabled = scheduled, SameDayEnabled = sameDay, SurpriseEnabled = surprise,
        IsDeliveryAvailable = available, MinimumPreparationHours = 2, WindowStartMinute = start, WindowEndMinute = end, AvailableDays = days
    };
ControllerContext UserContext() => new() { HttpContext = new DefaultHttpContext {
    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString())], "Fixture"))
} };
async Task<Order> Buy(string option, DateTime? requestedAt = null) {
    await using var context = new ApplicationDbContext(dbOptions);
    var result = await new CheckoutController(context, new AuthSession(), Scheduling(context)) { ControllerContext = UserContext() }
        .PlaceOrder(new CheckoutRequest { RequestId = Guid.NewGuid(), ProductId = cake, Quantity = 1, AddressId = address,
            RecipientName = "Fixture", PhoneNumber = "0771234567", GiftMessage = option == "Surprise" ? "Happy birthday!" : null,
            ExpectedTotal = 125, DeliveryOption = option, RequestedDeliveryAt = requestedAt });
    return (Order)((ObjectResult)result).Value!;
}
async Task<Order> CartCheckout(string option) {
    await using var context = new ApplicationDbContext(dbOptions);
    var result = await new CheckoutController(context, new AuthSession(), Scheduling(context)) { ControllerContext = UserContext() }
        .PlaceOrder(new CheckoutRequest { RequestId = Guid.NewGuid(), FromCart = true, AddressId = address,
            CartItems = [new CheckoutCartItem { ProductId = cake, Quantity = 1 }, new CheckoutCartItem { ProductId = flower, Quantity = 1 }],
            RecipientName = "Fixture", PhoneNumber = "0771234567", ExpectedTotal = 225, DeliveryOption = option });
    return (Order)((ObjectResult)result).Value!;
}
async Task<Order> CartOrder(string? option, DateTime? requestedAt = null) {
    await using var context = new ApplicationDbContext(dbOptions);
    return await new OrderService(context, new CouponService(context, new TestAuth(), clock), Scheduling(context)).CreateAsync(user,
        new CreateOrderRequest { AddressId = address, DeliveryOption = option, RequestedDeliveryAt = requestedAt });
}
async Task Reject<T>(Func<Task<T>> action, int status, string label) {
    try { await action(); throw new Exception("Expected rejection: " + label); }
    catch (ApiException error) { Check(error.StatusCode == status, label); }
}
void Check(bool condition, string label) {
    if (!condition) throw new Exception("FAIL " + label);
    checks++; Console.WriteLine("PASS " + label);
}
sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
sealed class TestAuth : IAuthService
{
    public string SessionVersion => "fixture";
    public UserResponse? Register(RegisterRequest request) => throw new NotSupportedException();
    public UserResponse? Login(LoginRequest request) => throw new NotSupportedException();
    public UserResponse? GetById(int id) => null;
}
