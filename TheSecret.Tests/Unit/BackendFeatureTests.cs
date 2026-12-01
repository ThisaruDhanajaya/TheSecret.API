using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.Models.DTOs.Cakes;
using TheSecret.Models.DTOs.ProductVariants;
using TheSecret.API.DTOs.GiftBoxes;
using TheSecret.API.DTOs.Returns;
using TheSecret.API.Models.Returns;
using TheSecret.API.Services.Returns;
using TheSecret.Services.Implementations;
using Xunit;
namespace TheSecret.Tests;
public class BackendFeatureTests
{
    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static SaveCustomGiftBoxDto Selection(int template, int quantity = 1) => new() { GiftBoxTemplateId = template, Items = [new() { ProductId = 1, Quantity = quantity }] };
    [Fact]
    public async Task GiftBoxUsesCurrentDealPriceAndEnforcesBudgetCapacityStockAndOwnership()
    {
        using var db = Database();
        db.Products.Add(new Product { Id = 1, Name = "Gift", Price = 11000, StockQuantity = 3, IsDealOfWeek = true, DealPrice = 5000 });
        await db.SaveChangesAsync();
        var service = new GiftBoxService(db);
        var template = await service.SaveTemplateAsync(null, new() { Name = "Small", Budget = 10000, MaxItems = 3 });
        var box = await service.SaveAsync("1", null, Selection(template.Id, 2));
        Assert.Equal(10000m, box.SelectedTotal);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.SaveAsync("2", box.Id, Selection(template.Id)));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveAsync("1", null, Selection(template.Id, 3)));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveAsync("1", null, Selection(template.Id, 4)));
        db.Products.Single().StockQuantity = 0; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveAsync("1", null, Selection(template.Id)));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveTemplateAsync(null, new() { Name = "Invalid", Budget = 15000 }));
    }
    [Fact]
    public async Task CakeQuoteRequiresFutureDeliveryAndOnlyOwnerCanAccept()
    {
        using var db = Database(); var service = new CakeRequestService(db);
        var dto = new CreateCakeRequestDto { Size = "2 kg", Flavor = "Chocolate", ContactNumber = "0771234567", DeliveryDate = DateTime.UtcNow.AddDays(5), ReferenceImages = ["/uploads/requests/cake.png"] };
        var cake = await service.CreateAsync(1, dto);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DecideAsync(cake.Id, 1, true));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ReviewAsync(cake.Id, 9, new(true, null, "Quote")));
        await service.ReviewAsync(cake.Id, 9, new(true, 12500m, "Includes delivery"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.DecideAsync(cake.Id, 2, true));
        Assert.Equal("Accepted", (await service.DecideAsync(cake.Id, 1, true)).Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CancelAsync(cake.Id, 1));
        dto.DeliveryDate = DateTime.UtcNow.AddDays(-1);
        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(1, dto));
    }
    [Fact]
    public async Task VariantsRejectForeignValuesAndDuplicateCombinationsAndPersistImages()
    {
        using var db = Database(); db.Products.AddRange(new Product { Id = 1, Name = "Cake" }, new Product { Id = 2, Name = "Other" }); await db.SaveChangesAsync();
        var service = new ProductVariantService(db);
        var option = await service.CreateOptionAsync(1, new() { Name = "Flavor" });
        var vanilla = await service.AddOptionValueAsync(option.Id, new() { Value = "Vanilla" });
        var other = await service.CreateOptionAsync(2, new() { Name = "Color" });
        var red = await service.AddOptionValueAsync(other.Id, new() { Value = "Red" });
        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateVariantAsync(1, new() { SKU = "INVALID", OptionValueIds = [red.Id] }));
        var variant = await service.CreateVariantAsync(1, new() { SKU = "VANILLA", Price = 2500, StockQuantity = 4, OptionValueIds = [vanilla.Id] });
        Assert.True(db.Products.Single(x => x.Id == 1).HasVariants);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateVariantAsync(1, new() { SKU = "DUPLICATE", OptionValueIds = [vanilla.Id] }));
        await service.AddImageAsync(variant.Id, new() { ImageUrl = "/uploads/variants/vanilla.png" });
        Assert.Single((await service.GetVariantsAsync(1)).Single().Images);
        await service.DeleteVariantAsync(variant.Id); Assert.Empty(await service.GetVariantsAsync(1, true));
    }
    private static async Task<(ReturnManagementService Service, ReturnPolicyService Policies)> Returns(ApplicationDbContext db)
    {
        db.Products.Add(new Product { Id = 1, Name = "Gift", CategoryId = 10 });
        db.Orders.Add(new Order { Id = 1, UserId = 1, Status = "Delivered", Subtotal = 2000, DiscountAmount = 200,
            Items = [new OrderItem { Id = 1, ProductId = 1, ProductName = "Gift", Quantity = 2, UnitPrice = 1000, LineTotal = 2000 }] });
        db.Deliveries.Add(new Delivery { OrderId = 1, DeliveredAt = DateTime.UtcNow.AddDays(-2) });
        await db.SaveChangesAsync();
        var gateway = new ReturnOrderGateway(db); var policies = new ReturnPolicyService(db, gateway);
        await policies.SaveAsync(new(ReturnPolicyScope.Store, 0, true, 7, true, true, true, false, true, false, true, true, "Seven days", true));
        return (new(db, policies, gateway), policies);
    }
    [Fact]
    public async Task ReturnsEnforceOwnershipRemainingQuantityAndDiscountedRefundAmount()
    {
        using var db = Database(); var (service, _) = await Returns(db);
        var dto = new CreateReturnDto(1, ReturnReason.Damaged, "Product arrived damaged", [new(1, 1, ["/uploads/requests/damage.png"])]);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateAsync(dto, "2"));
        var item = await service.CreateAsync(dto, "1"); Assert.Equal(900m, item.Items.Single().UnitPrice);
        var second = await service.CreateAsync(dto, "1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(dto, "1"));
        await service.CancelAsync(second.Id, "1");
        await service.ReviewAsync(item.Id, new(true, "Approved"), "9");
        await Assert.ThrowsAsync<ArgumentException>(() => service.InspectAsync(item.Id, new("Inspected", ReturnResolution.FullRefund, 1000), "9"));
        await service.InspectAsync(item.Id, new("Inspected", ReturnResolution.FullRefund, 900), "9");
        Assert.Equal(ReturnRefundStatus.Pending, item.RefundStatus);
        await service.ConfirmManualRefundAsync(item.Id, new("BANK-123", "Reconciled"), "9");
        Assert.Equal(ReturnRefundStatus.Paid, item.RefundStatus);
        await service.CompleteAsync(item.Id, "9"); Assert.Equal(ReturnStatus.Completed, item.Status);
    }
    [Fact]
    public async Task ProductPolicyOverridesStoreAndExpiredReturnsAreRejected()
    {
        using var db = Database(); var (service, policies) = await Returns(db);
        await policies.SaveAsync(new(ReturnPolicyScope.Product, 1, true, 1, true, true, true, false, true, false, true, true, "One day", true));
        var dto = new CreateReturnDto(1, ReturnReason.Damaged, "Product arrived damaged", [new(1, 1, ["/uploads/requests/damage.png"])]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(dto, "1"));
        Assert.Empty(db.ProductReturns);
    }
    [Fact]
    public async Task DefaultFourteenDayWindowUsesDeliveryRatherThanOrderCreation()
    {
        using var db = Database(); var (service, policies) = await Returns(db);
        await policies.DeleteAsync((await policies.GetAllAsync()).Single().Id);
        Assert.Equal(14, (await policies.ResolveAsync(1, null, 10)).ReturnDays);
        db.Orders.Single().CreatedAt = DateTime.UtcNow.AddDays(-100);
        db.Deliveries.Single().DeliveredAt = DateTime.UtcNow.AddDays(-13);
        await db.SaveChangesAsync();
        var dto = new CreateReturnDto(1, ReturnReason.Damaged, "Product arrived damaged", [new(1, 1, ["/uploads/requests/damage.png"])]);
        var created = await service.CreateAsync(dto, "1");
        Assert.Equal(14, created.Items.Single().AllowedReturnDays);
        db.Deliveries.Single().DeliveredAt = DateTime.UtcNow.AddDays(-14).AddMinutes(-1);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(dto, "1"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.EligibilityAsync(1, "2"));
        var json = System.Text.Json.JsonSerializer.SerializeToElement(await service.EligibilityAsync(1, "1"));
        Assert.False(json.GetProperty("items")[0].GetProperty("eligible").GetBoolean());
    }
    [Fact]
    public async Task DisabledPolicyPhotosAndUndeliveredOrdersAreEnforced()
    {
        using var db = Database(); var (service, policies) = await Returns(db);
        var dto = new CreateReturnDto(1, ReturnReason.Damaged, "Product arrived damaged", [new(1, 1, [])]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(dto, "1"));
        await policies.SaveAsync(new(ReturnPolicyScope.Product, 1, false, 14, true, true, true, false, false, false, true, true, "No returns", true));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(dto, "1"));
        var json = System.Text.Json.JsonSerializer.SerializeToElement(await service.EligibilityAsync(1, "1"));
        Assert.False(json.GetProperty("items")[0].GetProperty("eligible").GetBoolean());
        await policies.DeleteAsync((await policies.GetAllAsync()).Single(p => p.Scope == ReturnPolicyScope.Product).Id);
        db.Orders.Single().Status = "OutForDelivery"; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(dto, "1"));
    }
    [Fact]
    public void VariantMappingHasOneProductForeignKey()
    {
        using var db = Database();
        var variant = db.Model.FindEntityType(typeof(ProductVariant))!;
        Assert.Single(variant.GetForeignKeys(), x => x.PrincipalEntityType.ClrType == typeof(Product));
    }
    [Fact]
    public async Task SqlMigrationCreatesFeatureTablesWithoutPendingChanges()
    {
        var connection = $@"Server=(localdb)\MSSQLLocalDB;Database=TheSecret_FeatureChecks_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        try
        {
            await db.Database.MigrateAsync();
            Assert.False(db.Database.HasPendingModelChanges());
            Assert.Empty(await db.CakeRequests.ToListAsync());
            Assert.Empty(await db.GiftBoxTemplates.ToListAsync());
            Assert.Empty(await db.ProductReturns.ToListAsync());
            Assert.Empty(await db.ProductVariants.ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }}

