using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Options;
using TheSecret.Data.Context;
using TheSecret.Models.Configuration;
using TheSecret.Models.DTOs.Payments;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using TheSecret.Utility.Responses;
using Xunit;
namespace TheSecret.Tests;
public sealed class PaymentSqlFixture : IAsyncLifetime
{
    private readonly string connection = $@"Server=(localdb)\MSSQLLocalDB;Database=TheSecret_PaymentVerification_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
    public int AdminId { get; private set; }
    public int CustomerId { get; private set; }
    public int OtherId { get; private set; }
    public ApplicationDbContext Open() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
    public async Task InitializeAsync()
    {
        await using var db = Open();
        await db.GetService<IMigrator>().MigrateAsync("20261114081340_AddManagementModules");
        var admin = new User { FullName = "Admin", Email = "admin@payment.test", Role = "Admin" };
        var customer = new User { FullName = "Customer", Email = "customer@payment.test" };
        var other = new User { FullName = "Other", Email = "other@payment.test" };
        db.Users.AddRange(admin, customer, other); await db.SaveChangesAsync();
        AdminId = admin.Id; CustomerId = customer.Id; OtherId = other.Id;
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO RolePermissions ([Role], [Permission], IsGranted) VALUES ('Staff', 'tasks.manage', 1), ('Vendor', 'emails.manage', 0); INSERT INTO PermissionAuditLogs (ActorUserId, [Role], [Permission], WasGranted, IsGranted, CreatedAt) VALUES ({AdminId}, 'Staff', 'tasks.manage', 0, 1, SYSUTCDATETIME());");
        await db.Database.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM LegacyRolePermissionOverrides").SingleAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM LegacyPermissionAuditLogs").SingleAsync());
        Assert.Equal(4, await db.RolePermissions.CountAsync(x => x.RoleName == "Staff"));
        Assert.Contains("tasks.manage", (await db.PermissionAuditLogs.SingleAsync()).Details);
    }
    public async Task<int> NewOrderAsync(string status = "Pending")
    {
        await using var db = Open();
        var address = new Address { UserId = CustomerId, RecipientName = "Customer", PhoneNumber = "0771234567", AddressLine1 = "Test street", City = "Colombo" };
        db.Addresses.Add(address); await db.SaveChangesAsync();
        var order = new Order { UserId = CustomerId, AddressId = address.Id, TotalAmount = 100, Subtotal = 100, Status = status, Fulfillment = "Pickup" };
        db.Orders.Add(order); await db.SaveChangesAsync(); return order.Id;
    }
    public async Task DisposeAsync() { await using var db = Open(); await db.Database.EnsureDeletedAsync(); }
}
public sealed class PaymentVerificationTests(PaymentSqlFixture fixture) : IClassFixture<PaymentSqlFixture>
{
    private static Microsoft.Extensions.Options.IOptions<BankTransferSettings> BankSettings() =>
        Options.Create(new BankTransferSettings { BankName = "Test bank", AccountName = "Store", AccountNumber = "123" });
    [Fact]
    public async Task ReceiptUploadValidatesOwnershipContentAndReviewBeforeSettlement()
    {
        var order = await fixture.NewOrderAsync(); var payment = await Start(order);
        var proof = new BankProofSubmission("Sender", DateTime.UtcNow.Date, null, "Test receipt", "receipt.pdf", "application/pdf", "%PDF-1.4\nTest receipt"u8.ToArray());
        await Assert.ThrowsAsync<ApiException>(() => Call(s => s.SubmitProofAsync(order, fixture.OtherId, proof)));
        await Assert.ThrowsAsync<ApiException>(() => Call(s => s.SubmitProofAsync(order, fixture.CustomerId, proof with { Content = "fake receipt"u8.ToArray() })));
        await Assert.ThrowsAsync<ApiException>(() => Call(s => s.SubmitProofAsync(order, fixture.CustomerId, proof with { Content = new byte[5242881] })));
        await Assert.ThrowsAsync<ApiException>(() => Call(s => s.SubmitProofAsync(order, fixture.CustomerId, proof with { TransferDate = DateTime.UtcNow.AddDays(2) })));
        var submitted = await Call(s => s.SubmitProofAsync(order, fixture.CustomerId, proof));
        Assert.Equal("Pending", submitted.Status); Assert.Equal("Submitted", submitted.BankClaimStatus);
        Assert.Equal("receipt.pdf", submitted.ProofFileName);
        Assert.Equal("Submitted", (await Call(s => s.SubmitProofAsync(order, fixture.CustomerId, proof))).BankClaimStatus);
        await Assert.ThrowsAsync<ApiException>(() => Call(s => s.GetProofAsync(payment.PaymentId, fixture.OtherId)));
        await Assert.ThrowsAsync<ApiException>(() => Call(s => s.GetProofAsync(payment.PaymentId, fixture.CustomerId, true)));
        Assert.Equal(proof.Content, (await Call(s => s.GetProofAsync(payment.PaymentId, fixture.AdminId, true))).Content);
        await Call(s => s.RejectBankAsync(payment.PaymentId, fixture.AdminId, new() { Reason = "Receipt does not match funds received" }));
        Assert.Equal("Receipt does not match funds received", (await Call(s => s.GetByOrderAsync(order, fixture.CustomerId)))!.RejectionReason);
        await Call(s => s.SubmitProofAsync(order, fixture.CustomerId, proof));
        Assert.Equal("Paid", (await Verify(payment.PaymentId, Guid.NewGuid().ToString("N"))).Status);
        await Assert.ThrowsAsync<ApiException>(() => Call(s => s.SubmitProofAsync(order, fixture.CustomerId, proof)));
    }

    [Fact]
    public async Task CodSurchargeIsQuotedAppliedOnceAndRemovedWhenSwitchingToBank()
    {
        var order = await fixture.NewOrderAsync();
        await using var db = fixture.Open();
        var service = new PaymentService(db, BankSettings(), Options.Create(new CodSettings { Surcharge = 25 }));
        Assert.Equal(125m, (await service.GetOptionsAsync(order, fixture.CustomerId)).CodTotal);
        await Assert.ThrowsAsync<ApiException>(() => service.SelectCodAsync(order, fixture.CustomerId));
        var cod = await service.InitiateAsync(fixture.CustomerId, new() { OrderId = order, PaymentMethod = "COD", ExpectedAmount = 125 });
        Assert.Equal(125m, cod.Amount);
        Assert.Equal(125m, (await service.SelectCodAsync(order, fixture.CustomerId)).Amount);
        var bank = await service.InitiateAsync(fixture.CustomerId, new() { OrderId = order, PaymentMethod = "BankTransfer" });
        Assert.Equal(100m, bank.Amount);
        Assert.Equal(0m, (await db.Orders.FindAsync(order))!.CodFee);
    }

    [Fact]
    public async Task CodMinimumAndDeliveryRestrictionsAreEnforced()
    {
        var order = await fixture.NewOrderAsync(); await using var db = fixture.Open();
        var service = new PaymentService(db, codOptions: Options.Create(new CodSettings { MinimumOrderAmount = 101 }));
        Assert.False((await service.GetOptionsAsync(order, fixture.CustomerId)).CodAllowed);
        await Assert.ThrowsAsync<ApiException>(() => service.SelectCodAsync(order, fixture.CustomerId));
        service = new PaymentService(db, codOptions: Options.Create(new CodSettings { AllowedDeliveryOptions = ["Standard"] }));
        Assert.False((await service.GetOptionsAsync(order, fixture.CustomerId)).CodAllowed);
    }
    private async Task<T> Call<T>(Func<PaymentService, Task<T>> action)
    {
        await using var db = fixture.Open(); return await action(new PaymentService(db, BankSettings()));
    }
    private Task<PaymentResponse> Start(int orderId, string method = "BankTransfer") => Call(s => s.InitiateAsync(fixture.CustomerId, new InitiatePaymentRequest { OrderId = orderId, PaymentMethod = method }));
    private Task<PaymentResponse> Submit(int orderId) => Call(s => s.SubmitBankReferenceAsync(orderId, fixture.CustomerId, new SubmitBankReferenceRequest { Reference = " customer-ref " }));
    private Task<PaymentResponse> Verify(int paymentId, string transactionId, decimal amount = 100) => Call(s => s.VerifyBankAsync(paymentId, fixture.AdminId, new VerifyBankPaymentRequest { BankTransactionId = transactionId, ConfirmedAmount = amount }));
    [Fact]
    public async Task BankSubmissionRejectResubmitVerifyAndRetryKeepAuditAndAmountsCorrect()
    {
        var order = await fixture.NewOrderAsync(); var payment = await Start(order);
        Assert.Equal(payment.PaymentId, (await Start(order)).PaymentId);
        await Assert.ThrowsAsync<ApiException>(() => Verify(payment.PaymentId, "no-submission"));
        Assert.Equal("Pending", (await Submit(order)).Status);
        Assert.Equal("Submitted", (await Submit(order)).BankClaimStatus);
        Assert.Equal(400, (await Assert.ThrowsAsync<ApiException>(() => Verify(payment.PaymentId, "mismatch", 99))).StatusCode);
        await Call(s => s.RejectBankAsync(payment.PaymentId, fixture.AdminId, new RejectBankPaymentRequest { Reason = "Not received" }));
        await using (var db = fixture.Open()) { var claim = await db.BankTransferClaims.SingleAsync(c => c.PaymentId == payment.PaymentId); Assert.Equal("Rejected", claim.Status); Assert.Equal(fixture.AdminId, claim.ReviewedByUserId); Assert.Equal("Pending", (await db.Payments.FindAsync(payment.PaymentId))!.Status); }
        await Submit(order);
        await using (var db = fixture.Open()) { var claim = await db.BankTransferClaims.SingleAsync(c => c.PaymentId == payment.PaymentId); Assert.Null(claim.ReviewedAt); Assert.Null(claim.AdminNote); }
        var reference = Guid.NewGuid().ToString("N"); Assert.Equal("Paid", (await Verify(payment.PaymentId, reference)).Status);
        Assert.Equal("Paid", (await Verify(payment.PaymentId, reference)).Status);
        await Assert.ThrowsAsync<ApiException>(() => Verify(payment.PaymentId, "different"));
        await using var check = fixture.Open(); Assert.Equal("Paid", (await check.Orders.FindAsync(order))!.PaymentStatus);
        Assert.Equal(reference, (await check.Payments.FindAsync(payment.PaymentId))!.TransactionReference);
        Assert.Single(await check.BankTransferClaims.Where(c => c.PaymentId == payment.PaymentId).ToListAsync());
    }
    [Fact]
    public async Task OwnershipAndAdminIdentityAreEnforced()
    {
        var order = await fixture.NewOrderAsync(); var payment = await Start(order);
        Assert.Equal(404, (await Assert.ThrowsAsync<ApiException>(() => Call(s => s.SubmitBankReferenceAsync(order, fixture.OtherId, new SubmitBankReferenceRequest { Reference = "other" })))).StatusCode);
        await Submit(order);
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiException>(() => Call(s => s.VerifyBankAsync(payment.PaymentId, fixture.CustomerId, new VerifyBankPaymentRequest { BankTransactionId = "forbidden", ConfirmedAmount = 100 })))).StatusCode);
    }
    [Fact]
    public async Task BankTransactionCannotSettleTwoOrders()
    {
        var firstOrder = await fixture.NewOrderAsync(); var secondOrder = await fixture.NewOrderAsync();
        var first = await Start(firstOrder); var second = await Start(secondOrder); await Submit(firstOrder); await Submit(secondOrder);
        var reference = Guid.NewGuid().ToString("N"); await Verify(first.PaymentId, reference);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => Verify(second.PaymentId, reference))).StatusCode);
        await using var db = fixture.Open(); Assert.Equal("Pending", (await db.Payments.FindAsync(second.PaymentId))!.Status);
    }
    [Fact]
    public async Task CodDeliveryDoesNotMarkPaidUntilCollectionIsConfirmed()
    {
        var order = await fixture.NewOrderAsync("Ready"); var payment = await Start(order, "COD");
        Task<PaymentResponse> Confirm(decimal amount = 100) => Call(s => s.ConfirmCodAsync(payment.PaymentId, fixture.AdminId, new ConfirmCodPaymentRequest { CollectedAmount = amount }));
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => Confirm())).StatusCode);
        await using (var db = fixture.Open())
        {
            await new OrderService(db, null!, null!, null!).UpdateStatusAsync(order, "Delivered");
            Assert.Equal("Pending", (await db.Payments.FindAsync(payment.PaymentId))!.Status);
            Assert.Equal("Pending", (await db.Orders.FindAsync(order))!.PaymentStatus);
        }
        Assert.Equal(400, (await Assert.ThrowsAsync<ApiException>(() => Confirm(99))).StatusCode);
        Assert.Equal("Paid", (await Confirm()).Status); Assert.Equal("Paid", (await Confirm()).Status);
        await using var check = fixture.Open(); var collection = Assert.Single(await check.CodCollections.Where(c => c.PaymentId == payment.PaymentId).ToListAsync());
        Assert.Equal(fixture.AdminId, collection.CollectedByUserId); Assert.Equal(100, collection.CollectedAmount);
    }
    [Fact]
    public async Task ConcurrentVerificationIsIdempotentAndDifferentSettlementsAreBlocked()
    {
        var order = await fixture.NewOrderAsync(); var payment = await Start(order); await Submit(order); var reference = Guid.NewGuid().ToString("N");
        var results = await Task.WhenAll(Verify(payment.PaymentId, reference), Verify(payment.PaymentId, reference)); Assert.All(results, r => Assert.Equal("Paid", r.Status));
        var otherOrder = await fixture.NewOrderAsync(); var other = await Start(otherOrder); await Submit(otherOrder);
        await using (var db = fixture.Open()) { db.Payments.Add(new Payment { OrderId = otherOrder, Method = "Card", Status = "Paid", Amount = 100 }); await db.SaveChangesAsync(); }
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => Verify(other.PaymentId, Guid.NewGuid().ToString("N")))).StatusCode);
    }
    [Fact]
    public async Task MethodChangesInvalidateStaleBankClaimsAndPaginationIsBounded()
    {
        var order = await fixture.NewOrderAsync(); var bank = await Start(order); await Submit(order);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => Start(order, "COD"))).StatusCode);
        await Call(s => s.RejectBankAsync(bank.PaymentId, fixture.AdminId, new RejectBankPaymentRequest { Reason = "Transfer not received" }));
        await Start(order, "COD");
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => Verify(bank.PaymentId, "stale"))).StatusCode);
        var pending = await Call(s => s.GetPendingPaymentsAsync(1, 1)); Assert.Single(pending.Items); Assert.True(pending.TotalCount >= 1);
        await Assert.ThrowsAsync<ApiException>(() => Call(s => s.GetPendingPaymentsAsync(0, 100)));
        await Assert.ThrowsAsync<ApiException>(() => Start(order, "Card"));
    }
    [Fact]
    public async Task ConcurrentOrdersCannotReuseOneBankTransaction()
    {
        var orderA = await fixture.NewOrderAsync(); var orderB = await fixture.NewOrderAsync();
        var paymentA = await Start(orderA); var paymentB = await Start(orderB); await Submit(orderA); await Submit(orderB);
        var reference = Guid.NewGuid().ToString("N");
        var results = await Task.WhenAll(Record.ExceptionAsync(() => Verify(paymentA.PaymentId, reference)), Record.ExceptionAsync(() => Verify(paymentB.PaymentId, reference)));
        Assert.Single(results, r => r is null);
        Assert.Single(results, r => r is ApiException { StatusCode: 409 } or DbUpdateException);
        await using var db = fixture.Open();
        Assert.Equal(1, await db.Payments.CountAsync(p => (p.Id == paymentA.PaymentId || p.Id == paymentB.PaymentId) && p.Status == "Paid"));
        Assert.Equal(1, await db.BankTransferClaims.CountAsync(c => c.VerifiedTransactionId == reference));
    }
    [Fact]
    public async Task InstructionsExposeOnlyConfiguredReceivingAccountAndDisabledTransfersAreRejected()
    {
        await using var db = fixture.Open();
        var settings = new BankTransferSettings { Enabled = true, BankName = "Test bank", AccountName = "Store", AccountNumber = "123", BranchName = "Colombo" };
        var service = new PaymentService(db, Options.Create(settings)); Assert.Equal("123", (await service.GetBankTransferInstructionsAsync()).AccountNumber);
        settings.Enabled = false; await Assert.ThrowsAsync<ApiException>(() => service.GetBankTransferInstructionsAsync());
        await Assert.ThrowsAsync<ApiException>(() => service.InitiateAsync(fixture.CustomerId, new InitiatePaymentRequest { OrderId = 1, PaymentMethod = "BankTransfer" }));
    }

    [Fact]
    public async Task CodOptionsAndInitiationEnforceServerConfiguration()
    {
        var orderId = await fixture.NewOrderAsync();
        await using var db = fixture.Open();
        var settings = new CodSettings { Enabled = false };
        var service = new PaymentService(db, null, Options.Create(settings));
        Assert.False((await service.GetOptionsAsync(orderId, fixture.CustomerId)).CodAllowed);
        Assert.Equal(409, (await Assert.ThrowsAsync<ApiException>(() => service.SelectCodAsync(orderId, fixture.CustomerId))).StatusCode);
        settings.Enabled = true;
        settings.MaximumOrderAmount = 99;
        Assert.False((await service.GetOptionsAsync(orderId, fixture.CustomerId)).CodAllowed);
        settings.MaximumOrderAmount = 100;
        settings.AllowedBranchIds = [999];
        Assert.False((await service.GetOptionsAsync(orderId, fixture.CustomerId)).CodAllowed);
        settings.AllowedBranchIds = [];
        var order = await db.Orders.FindAsync(orderId);
        order!.Fulfillment = "Delivery";
        await db.SaveChangesAsync();
        settings.AllowedCities = ["Kandy"];
        Assert.False((await service.GetOptionsAsync(orderId, fixture.CustomerId)).CodAllowed);
        settings.AllowedCities = ["Colombo"];
        Assert.True((await service.GetOptionsAsync(orderId, fixture.CustomerId)).CodAllowed);
        Assert.False((await service.GetOptionsAsync(orderId, fixture.CustomerId)).CardAllowed);
        Assert.Equal(404, (await Assert.ThrowsAsync<ApiException>(() => service.GetOptionsAsync(orderId, fixture.OtherId))).StatusCode);
        Assert.Equal("Pending", (await service.SelectCodAsync(orderId, fixture.CustomerId)).Status);
    }
}
