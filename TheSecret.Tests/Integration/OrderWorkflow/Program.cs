using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.Configuration;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.DTOs.Checkout;
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using TheSecret.Services.Interfaces;

var database = "TheSecret_OrderWorkflow_" + Guid.NewGuid().ToString("N");
var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(
    $@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True").Options;
var checks = 0;
try {
    await using var db = new ApplicationDbContext(options);
    await db.Database.MigrateAsync();
    var customer = new User { FullName = "Order customer", Email = "workflow@example.test", PhoneNumber = "0770000000", PasswordHash = "fixture-secret" };
    var other = new User { FullName = "Other customer", Email = "other@example.test", PasswordHash = "other-secret" };
    var product = new Product { Name = "Workflow gift", SKU = "FLOW-TEST", Price = 100, StockQuantity = 20, IsActive = true };
    db.Users.AddRange(customer, other); db.Products.Add(product);
    db.StoreSettings.Add(new StoreSetting { StoreName = "Workflow store", Address = "Store street", BaseDeliveryFee = 25, IsStoreOpen = true, IsDeliveryEnabled = true, IsPickupEnabled = true });
    await db.SaveChangesAsync();
    var address = new Address { UserId = customer.Id, RecipientName = "Saved name", PhoneNumber = "0771111111",
        AddressLine1 = "12 Original Road", AddressLine2 = "Apartment 4", City = "Colombo", District = "Colombo", PostalCode = "00100" };
    db.Addresses.Add(address); await db.SaveChangesAsync();
    var scheduling = new DeliveryOptionsService(db, TimeProvider.System, Options.Create(new DeliverySchedulingSettings()));
    var orders = new OrderService(db, new CouponService(db, new TestAuth(), TimeProvider.System), scheduling);
    var deliveries = new DeliveryService(db, scheduling);
    var checkout = new CheckoutController(db, new AuthSession(), scheduling) { ControllerContext = new ControllerContext {
        HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, customer.Id.ToString())], "fixture")) } } };
    async Task<Order> Buy(bool pickup = false) {
        return (Order)((ObjectResult)await checkout.PlaceOrder(new CheckoutRequest {
            RequestId = Guid.NewGuid(), ProductId = product.Id, Quantity = 1, Fulfillment = pickup ? "Pickup" : "Gift",
            AddressId = pickup ? null : address.Id, PickupLocationId = pickup ? "store-1" : null,
            RecipientName = "Gift recipient", PhoneNumber = "0772222222", GiftMessage = "Happy birthday", ExpectedTotal = pickup ? 100 : 125
        })).Value!;
    }
    var order = await Buy();
    var delivery = await db.Deliveries.SingleAsync(d => d.OrderId == order.Id);
    Check(order.Status == "Pending" && (await orders.GetAllAsync()).Any(o => o.Id == order.Id), "purchase appears in admin Orders as Pending");
    Check(!(await deliveries.GetAllAsync()).Any(), "pending orders stay out of the dispatch queue");
    Check((await new DashboardService(db).GetSummaryAsync()).PendingDeliveries == 0, "dashboard does not count unprepared orders as pending dispatch");
    await Reject(() => deliveries.AssignAsync(delivery.Id, new() { RiderName = "Rider", RiderPhone = "0773333333" }), "rider cannot be assigned before Ready");
    await Reject(() => orders.UpdateStatusAsync(order.Id, "Ready"), "order preparation stages cannot be skipped");
    foreach (var status in new[] { "Confirmed", "Preparing" }) {
        await orders.UpdateStatusAsync(order.Id, status);
        Check(!(await deliveries.GetAllAsync()).Any(), status + " orders stay out of the dispatch queue");
    }
    await orders.UpdateStatusAsync(order.Id, "Ready");
    await orders.UpdateStatusAsync(order.Id, "Ready");
    Check((await deliveries.GetAllAsync()).Count == 1 && await db.Deliveries.CountAsync(d => d.OrderId == order.Id) == 1,
        "Ready enters dispatch once and repeated updates cannot duplicate delivery");
    Check((await new DashboardService(db).GetSummaryAsync()).PendingDeliveries == 1, "dashboard pending delivery count updates at Ready");
    address.AddressLine1 = "Changed address-book street"; await db.SaveChangesAsync();
    var result = (OkObjectResult)await new AdminOrdersController(orders, db).List();
    var json = JsonSerializer.SerializeToElement(result.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    var detail = json.EnumerateArray().Single(o => o.GetProperty("id").GetInt32() == order.Id);
    Check(detail.GetProperty("customerName").GetString() == customer.FullName && detail.GetProperty("customerEmail").GetString() == customer.Email,
        "admin details include actual customer identity and contact information");
    var recipient = detail.GetProperty("address");
    Check(recipient.GetProperty("addressLine1").GetString() == "12 Original Road"
        && recipient.GetProperty("addressLine2").GetString() == "Apartment 4"
        && recipient.GetProperty("postalCode").GetString() == "00100"
        && recipient.GetProperty("recipientName").GetString() == "Gift recipient"
        && recipient.GetProperty("phoneNumber").GetString() == "0772222222", "admin sees the complete order address snapshot and gift recipient");
    Check(!detail.TryGetProperty("sessionVersion", out _) && !json.ToString().Contains("fixture-secret"), "admin response excludes authentication secrets");
    Check(await orders.GetByIdAsync(order.Id, other.Id) is null, "customer order ownership remains enforced");
    await deliveries.AssignAsync(delivery.Id, new() { RiderName = "Rider", RiderPhone = "0773333333" });
    await deliveries.UpdateStatusAsync(delivery.Id, "PickedUp");
    await deliveries.UpdateStatusAsync(delivery.Id, "OutForDelivery");
    Check((await orders.GetByIdAsync(order.Id, customer.Id))!.Status == "OutForDelivery", "dispatch synchronizes the order status");
    await Reject(() => deliveries.UpdateStatusAsync(delivery.Id, "Cancelled"), "in-transit orders cannot be cancelled");
    await deliveries.UpdateStatusAsync(delivery.Id, "Failed");
    Check((await orders.GetByIdAsync(order.Id, customer.Id))!.Status == "Ready", "failed delivery returns the order to Ready for redispatch");
    await deliveries.AssignAsync(delivery.Id, new() { RiderName = "Replacement", RiderPhone = "0774444444" });
    await deliveries.UpdateStatusAsync(delivery.Id, "PickedUp");
    await deliveries.UpdateStatusAsync(delivery.Id, "OutForDelivery");
    await Reject(() => deliveries.UpdateStatusAsync(delivery.Id, "Delivered"), "completion requires a valid payment choice");
    await new PaymentService(db).SelectCodAsync(order.Id, customer.Id);
    await deliveries.UpdateStatusAsync(delivery.Id, "Delivered");
    Check((await orders.GetByIdAsync(order.Id, customer.Id))!.Status == "Delivered" && delivery.DeliveredAt.HasValue,
        "completion synchronizes delivery and order with a delivered timestamp");
    var cancelled = await Buy();
    await Ready(cancelled.Id);
    var cancelDelivery = await db.Deliveries.SingleAsync(d => d.OrderId == cancelled.Id);
    var stockBeforeCancellation = await db.Products.AsNoTracking().Where(p => p.Id == product.Id).Select(p => p.StockQuantity).SingleAsync();
    await deliveries.UpdateStatusAsync(cancelDelivery.Id, "Cancelled");
    Check((await orders.GetByIdAsync(cancelled.Id, customer.Id))!.Status == "Cancelled" && cancelDelivery.Status == "Cancelled"
        && await db.Products.AsNoTracking().Where(p => p.Id == product.Id).Select(p => p.StockQuantity).SingleAsync() == stockBeforeCancellation + 1,
        "delivery cancellation updates the order and releases its reserved stock");
    var pickup = await Buy(true); await Ready(pickup.Id);
    Check(!await db.Deliveries.AnyAsync(d => d.OrderId == pickup.Id), "Ready pickup orders never create courier deliveries");
    var legacy = new Order { UserId = customer.Id, AddressId = address.Id, Status = "Preparing", DeliveryFee = 40, RequestedDeliveryAt = DateTime.UtcNow.AddDays(1) };
    db.Orders.Add(legacy); await db.SaveChangesAsync();
    await orders.UpdateStatusAsync(legacy.Id, "Ready");
    Check(await db.Deliveries.AnyAsync(d => d.OrderId == legacy.Id && d.DeliveryFee == 40 && d.ScheduledAt == legacy.RequestedDeliveryAt),
        "Ready automatically creates missing legacy deliveries with the accepted fee and schedule");
    Console.WriteLine($"Passed {checks} order and delivery workflow checks.");
    async Task Ready(int id) { foreach (var status in new[] { "Confirmed", "Preparing", "Ready" }) await orders.UpdateStatusAsync(id, status); }
    async Task Reject(Func<Task<bool>> action, string label) {
        try { await action(); throw new Exception("Expected rejection: " + label); }
        catch (ApiException error) { Check(error.StatusCode == 409, label); }
    }
    void Check(bool condition, string label) { if (!condition) throw new Exception("FAIL " + label); checks++; Console.WriteLine("PASS " + label); }
}
finally {
    if (!database.StartsWith("TheSecret_OrderWorkflow_")) throw new InvalidOperationException("Unexpected test database");
    await using var cleanup = new ApplicationDbContext(options); await cleanup.Database.EnsureDeletedAsync();
}

sealed class TestAuth : IAuthService {
    public string SessionVersion => "fixture";
    public UserResponse? Register(RegisterRequest request) => throw new NotSupportedException();
    public UserResponse? Login(LoginRequest request) => throw new NotSupportedException();
    public UserResponse? GetById(int id) => null;
}
