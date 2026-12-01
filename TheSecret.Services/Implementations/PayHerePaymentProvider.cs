using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheSecret.Data.Context;
using TheSecret.Models.Configuration;
using TheSecret.Models.DTOs.Payments;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class PayHerePaymentProvider(ApplicationDbContext db, IOptions<PayHereSettings> options) : ICardPaymentProvider
{
    private readonly PayHereSettings settings = options.Value;
    public bool IsConfigured => settings.IsConfigured();
    public IReadOnlyList<string> SupportedNetworks => IsConfigured ? settings.SupportedNetworks : [];
    private static string Md5(string text) => Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(text)));

    public async Task<CardCheckoutSession> CreateSessionAsync(CardSessionRequest request, int customerId)
    {
        if (!IsConfigured) throw ApiException.Conflict("PayHere is not configured. Choose another payment method.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await db.Orders.AnyAsync(o => o.Id == request.OrderId && o.UserId == customerId))
            throw ApiException.Missing("Order not found.");
        var order = await CommerceLocks.OrderAsync(db, request.OrderId);
        if (order.UserId != customerId) throw ApiException.Missing("Order not found.");
        if (order.Status is "Cancelled" or "Delivered" || order.PaymentStatus is "Paid" or "Chargeback" or "ReviewRequired"
            || await db.Payments.AnyAsync(p => p.OrderId == order.Id && p.Status == "Paid"))
            throw ApiException.Conflict("This order cannot accept a card payment.");
        var amount = order.TotalAmount - order.CodFee;
        if (amount <= 0 || request.ExpectedAmount != amount) throw ApiException.Conflict("The order total changed. Refresh your order.");
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == customerId);
        var address = await db.Addresses.AsNoTracking().SingleOrDefaultAsync(a => a.Id == order.AddressId && a.UserId == customerId);
        var store = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1);
        var phone = user.PhoneNumber?.Trim();
        if (string.IsNullOrWhiteSpace(phone)) phone = address?.PhoneNumber?.Trim();
        var billingAddress = address is null ? store?.Address : string.Join(", ", new[] { address.AddressLine1, address.AddressLine2 }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var city = address?.City ?? store?.City;
        if (string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(billingAddress) || string.IsNullOrWhiteSpace(city))
            throw ApiException.Invalid("A contact phone number, address and city are required for PayHere checkout.");
        if (store?.Currency is string currency && currency != "LKR") throw ApiException.Conflict("This checkout supports LKR card payments only.");
        var pending = await db.Payments.SingleOrDefaultAsync(p => p.OrderId == order.Id && p.Status == "Pending");
        if (pending is not null && await db.BankTransferClaims.AnyAsync(c => c.PaymentId == pending.Id && c.Status == "Submitted"))
            throw ApiException.Conflict("Your bank transfer is awaiting verification.");
        Payment payment;
        if (pending is { Method: "Card", Provider: "PayHere" } && pending.Amount == amount) payment = pending;
        else
        {
            if (pending is not null) pending.Status = "Cancelled";
            payment = new Payment { OrderId = order.Id, Amount = amount, Currency = "LKR", Method = "Card", Provider = "PayHere", Status = "Pending" };
            db.Payments.Add(payment);
        }
        payment.BillingName = request.BillingName.Trim(); payment.BillingEmail = request.BillingEmail.Trim();
        order.TotalAmount = amount; order.CodFee = 0; order.PaymentStatus = "Pending";
        await db.SaveChangesAsync();
        var reference = $"PAY-{payment.Id}";
        var formattedAmount = amount.ToString("0.00", CultureInfo.InvariantCulture);
        var names = payment.BillingName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var fields = new Dictionary<string, string>
        {
            ["merchant_id"] = settings.MerchantId, ["notify_url"] = settings.NotifyUrl,
            ["order_id"] = reference, ["items"] = $"The Secret order #{order.Id}",
            ["amount"] = formattedAmount, ["currency"] = "LKR",
            ["hash"] = Md5(settings.MerchantId + reference + formattedAmount + "LKR" + Md5(settings.MerchantSecret)),
            ["first_name"] = names[0], ["last_name"] = names.Length > 1 ? names[1] : names[0],
            ["email"] = payment.BillingEmail, ["phone"] = phone, ["address"] = billingAddress,
            ["city"] = city, ["country"] = "Sri Lanka",
            ["return_url"] = settings.CustomerAppUrl.TrimEnd('/') + $"/payment/{order.Id}",
            ["cancel_url"] = settings.CustomerAppUrl.TrimEnd('/') + $"/payment/{order.Id}"
        };
        await transaction.CommitAsync();
        return new(new PaymentResponse { PaymentId = payment.Id, OrderId = order.Id, Method = "Card", Status = payment.Status, Amount = amount, Currency = "LKR" }, settings.Sandbox, fields);
    }

    public async Task HandleNotificationAsync(IReadOnlyDictionary<string, string> fields)
    {
        if (!IsConfigured) throw ApiException.Conflict("PayHere is not configured.");
        string Field(string name) => fields.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) && value.Length <= 150
            ? value : throw ApiException.Invalid("Invalid payment notification.");
        var merchant = Field("merchant_id"); var reference = Field("order_id"); var amountText = Field("payhere_amount");
        var currency = Field("payhere_currency"); var status = Field("status_code"); var signature = Field("md5sig");
        var providerReference = Field("payment_id");
        if (merchant != settings.MerchantId || currency != "LKR" || status is not ("2" or "0" or "-1" or "-2" or "-3"))
            throw ApiException.Invalid("Invalid payment notification.");
        byte[] supplied;
        try { supplied = Convert.FromHexString(signature); } catch (FormatException) { throw ApiException.Invalid("Invalid payment signature."); }
        var expected = Convert.FromHexString(Md5(merchant + reference + amountText + currency + status + Md5(settings.MerchantSecret)));
        if (!CryptographicOperations.FixedTimeEquals(expected, supplied)) throw ApiException.Invalid("Invalid payment signature.");
        if (!reference.StartsWith("PAY-", StringComparison.Ordinal) || !int.TryParse(reference.AsSpan(4), out var paymentId)
            || !decimal.TryParse(amountText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
            throw ApiException.Invalid("Invalid payment reference or amount.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        var orderId = await db.Payments.Where(p => p.Id == paymentId && p.Method == "Card" && p.Provider == "PayHere")
            .Select(p => (int?)p.OrderId).SingleOrDefaultAsync() ?? throw ApiException.Missing("Payment not found.");
        var order = await CommerceLocks.OrderAsync(db, orderId);
        var payment = await db.Payments.SingleAsync(p => p.Id == paymentId);
        if (payment.Amount != amount || payment.Currency != currency) throw ApiException.Invalid("Notification amount or currency does not match the payment.");
        if (await db.Payments.AnyAsync(p => p.Id != payment.Id && p.Provider == "PayHere" && p.TransactionReference == providerReference))
            throw ApiException.Conflict("This transaction is already recorded.");
        if (payment.TransactionReference is not null && payment.TransactionReference != providerReference)
            throw ApiException.Conflict("A different transaction is already recorded for this payment.");
        // Pending/failure callbacks cannot reverse a settled or charged-back payment.
        if (payment.Status == "Chargeback" || payment.Status == "Paid" && status != "-3") return;
        if (status == "2")
        {
            payment.TransactionReference = providerReference;
            var competingPaid = await db.Payments.AnyAsync(p => p.OrderId == order.Id && p.Id != payment.Id && p.Status == "Paid");
            var bankUnderReview = await db.BankTransferClaims.AnyAsync(c => c.Payment.OrderId == order.Id && c.PaymentId != payment.Id && c.Status == "Submitted");
            if (competingPaid || bankUnderReview || order.Status == "Cancelled" || order.TotalAmount != payment.Amount)
            {
                // Preserve the verified receipt of funds for admin reconciliation instead of fulfilling twice.
                payment.Status = "ReviewRequired";
                if (!competingPaid) order.PaymentStatus = "ReviewRequired";
            }
            else
            {
                payment.Status = "Paid"; payment.PaidAt ??= DateTime.UtcNow; order.PaymentStatus = "Paid";
                if (order.Status == "Pending") order.Status = "Confirmed";
                foreach (var other in await db.Payments.Where(p => p.OrderId == order.Id && p.Id != payment.Id && p.Status == "Pending").ToListAsync())
                    other.Status = "Cancelled";
            }
        }
        else if (status == "-3")
        {
            payment.TransactionReference = providerReference; payment.Status = "Chargeback";
            if (!await db.Payments.AnyAsync(p => p.OrderId == order.Id && p.Id != payment.Id && p.Status == "Paid")) order.PaymentStatus = "Chargeback";
        }
        else if (payment.Status is not ("ReviewRequired" or "Paid"))
        {
            if (status == "0" && payment.Status != "Pending") return;
            // No provider reference is reserved for a failed attempt, allowing a new hosted checkout retry.
            payment.Status = status == "0" ? "Pending" : status == "-1" ? "Cancelled" : "Failed";
        }
        await db.SaveChangesAsync(); await transaction.CommitAsync();
    }
}
