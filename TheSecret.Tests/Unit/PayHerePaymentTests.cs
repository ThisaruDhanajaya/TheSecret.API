using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;
using TheSecret.Models.DTOs.Payments;
using TheSecret.Services.Implementations;
using TheSecret.Utility.Responses;
using Xunit;

namespace TheSecret.Tests;

public sealed class PayHerePaymentTests(PaymentSqlFixture fixture) : IClassFixture<PaymentSqlFixture>
{
    private static PayHereSettings Settings() => new() { Enabled = true, Sandbox = true, MerchantId = "TEST123", MerchantSecret = "test-only-secret", NotifyUrl = "https://payments.example.test/api/payments/payhere/notify", CustomerAppUrl = "https://shop.example.test" };
    private static CardSessionRequest Request(int orderId, decimal amount = 100) => new() { OrderId = orderId, ExpectedAmount = amount, BillingName = "Test Customer", BillingEmail = "customer@example.test" };
    private async Task<CardCheckoutSession> Start(int orderId)
    {
        await using var db = fixture.Open(); return await new PayHerePaymentProvider(db, Options.Create(Settings())).CreateSessionAsync(Request(orderId), fixture.CustomerId);
    }
    private static Dictionary<string, string> Notification(CardCheckoutSession session, string status = "2", string? transaction = null, string? amount = null)
    {
        var fields = new Dictionary<string, string> { ["merchant_id"] = Settings().MerchantId, ["order_id"] = session.Fields["order_id"], ["payment_id"] = transaction ?? $"TRANSACTION-{session.Payment.PaymentId}", ["payhere_amount"] = amount ?? session.Fields["amount"], ["payhere_currency"] = "LKR", ["status_code"] = status };
        static string Hash(string value) => Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(value)));
        fields["md5sig"] = Hash(fields["merchant_id"] + fields["order_id"] + fields["payhere_amount"] + fields["payhere_currency"] + status + Hash(Settings().MerchantSecret));
        return fields;
    }
    private async Task Notify(Dictionary<string, string> fields)
    {
        await using var db = fixture.Open(); await new PayHerePaymentProvider(db, Options.Create(Settings())).HandleNotificationAsync(fields);
    }

    [Fact]
    public async Task SessionsAreOwnedAmountCheckedAndReusedWithoutExposingMerchantSecret()
    {
        var orderId = await fixture.NewOrderAsync(); await using var db = fixture.Open();
        var provider = new PayHerePaymentProvider(db, Options.Create(Settings()));
        Assert.True((await new PaymentService(db, payHereOptions: Options.Create(Settings())).GetOptionsAsync(orderId, fixture.CustomerId)).CardAllowed);
        await Assert.ThrowsAsync<ApiException>(() => provider.CreateSessionAsync(Request(orderId), fixture.OtherId));
        await Assert.ThrowsAsync<ApiException>(() => provider.CreateSessionAsync(Request(orderId, 99), fixture.CustomerId));
        var session = await provider.CreateSessionAsync(Request(orderId), fixture.CustomerId);
        Assert.Equal("100.00", session.Fields["amount"]); Assert.Equal("LKR", session.Fields["currency"]);
        Assert.DoesNotContain(Settings().MerchantSecret, session.Fields.Values);
        Assert.Equal("Pending", session.Payment.Status);
        Assert.Equal(session.Payment.PaymentId, (await provider.CreateSessionAsync(Request(orderId), fixture.CustomerId)).Payment.PaymentId);
        Assert.Single(await db.Payments.Where(p => p.OrderId == orderId).ToListAsync());
        Assert.Equal("customer@example.test", (await db.Payments.FindAsync(session.Payment.PaymentId))!.BillingEmail);
    }

    [Fact]
    public async Task OnlyVerifiedExactNotificationsSettleAndChargebacksCannotBeOverwritten()
    {
        var orderId = await fixture.NewOrderAsync(); var session = await Start(orderId);
        var tampered = Notification(session); tampered["md5sig"] = new string('0', 32);
        await Assert.ThrowsAsync<ApiException>(() => Notify(tampered));
        await Assert.ThrowsAsync<ApiException>(() => Notify(Notification(session, amount: "99.00")));
        await Notify(Notification(session)); await Notify(Notification(session));
        await Notify(Notification(session, "-2"));
        await using (var db = fixture.Open())
        {
            var payment = (await db.Payments.FindAsync(session.Payment.PaymentId))!;
            Assert.Equal("Paid", payment.Status); Assert.NotNull(payment.PaidAt); Assert.Equal("PayHere", payment.Provider);
            Assert.Equal("Paid", (await db.Orders.FindAsync(orderId))!.PaymentStatus);
        }
        await Notify(Notification(session, "-3")); await Notify(Notification(session));
        await using var check = fixture.Open();
        Assert.Equal("Chargeback", (await check.Payments.FindAsync(session.Payment.PaymentId))!.Status);
        Assert.Equal("Chargeback", (await check.Orders.FindAsync(orderId))!.PaymentStatus);
    }

    [Fact]
    public async Task FailedAttemptCanRetryAndALateSuccessCancelsOtherPendingAttempts()
    {
        var orderId = await fixture.NewOrderAsync(); var first = await Start(orderId);
        await Notify(Notification(first, "-2")); var retry = await Start(orderId);
        Assert.NotEqual(first.Payment.PaymentId, retry.Payment.PaymentId);
        await Notify(Notification(first, "0")); // A stale pending callback must not revive a failed attempt.
        await using (var old = fixture.Open()) Assert.Equal("Failed", (await old.Payments.FindAsync(first.Payment.PaymentId))!.Status);
        await Notify(Notification(first));
        await using var db = fixture.Open();
        Assert.Equal("Cancelled", (await db.Payments.FindAsync(retry.Payment.PaymentId))!.Status);
        var latest = await new PaymentService(db).GetByOrderAsync(orderId, fixture.CustomerId);
        Assert.Equal("Paid", latest!.Status); Assert.Equal(first.Payment.PaymentId, latest.PaymentId);
    }

    [Fact]
    public async Task LateSuccessWithChangedOrderTotalIsHeldForReview()
    {
        var orderId = await fixture.NewOrderAsync(); var session = await Start(orderId);
        await using (var db = fixture.Open())
        {
            var service = new PaymentService(db, codOptions: Options.Create(new CodSettings { Surcharge = 30 }));
            await service.InitiateAsync(fixture.CustomerId, new() { OrderId = orderId, PaymentMethod = "COD", ExpectedAmount = 130 });
        }
        await Notify(Notification(session));
        await using var check = fixture.Open();
        Assert.Equal("ReviewRequired", (await check.Payments.FindAsync(session.Payment.PaymentId))!.Status);
        Assert.Equal("ReviewRequired", (await check.Orders.FindAsync(orderId))!.PaymentStatus);
        Assert.False((await new PaymentService(check).GetOptionsAsync(orderId, fixture.CustomerId)).CodAllowed);
        await Assert.ThrowsAsync<ApiException>(() => new PaymentService(check).SelectCodAsync(orderId, fixture.CustomerId));
    }

    [Fact]
    public async Task TransactionReferencesCannotSettleDifferentOrders()
    {
        var first = await Start(await fixture.NewOrderAsync()); var second = await Start(await fixture.NewOrderAsync());
        var transaction = Guid.NewGuid().ToString("N");
        await Notify(Notification(first, transaction: transaction));
        await Assert.ThrowsAsync<ApiException>(() => Notify(Notification(second, transaction: transaction)));
    }
}
