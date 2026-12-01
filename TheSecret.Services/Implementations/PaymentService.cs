using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Data.SqlClient;
using TheSecret.Models.Configuration;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Payments;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class PaymentService(ApplicationDbContext db, IOptions<BankTransferSettings>? bankTransferOptions = null, IOptions<CodSettings>? codOptions = null, IOptions<PayHereSettings>? payHereOptions = null) : IPaymentService
{
    private BankTransferSettings bankTransfer = bankTransferOptions?.Value ?? new();
    private CodSettings cod = codOptions?.Value ?? new();

    private async Task LoadConfigurationAsync()
    {
        var json = await db.StoreSettings.AsNoTracking().Where(s => s.Id == 1).Select(s => s.PaymentConfigurationJson).SingleOrDefaultAsync();
        if (json is null) return;
        var settings = System.Text.Json.JsonSerializer.Deserialize<PaymentConfiguration>(json)!;
        bankTransfer = settings.BankTransfer; cod = settings.CashOnDelivery;
    }

    public async Task<PaymentConfiguration> GetConfigurationAsync(int adminId)
    {
        await RequireAdminAsync(adminId); await LoadConfigurationAsync(); return new(bankTransfer, cod);
    }

    public async Task<PaymentConfiguration> UpdateConfigurationAsync(int adminId, PaymentConfiguration configuration)
    {
        await RequireAdminAsync(adminId);
        var bank = configuration.BankTransfer; var cash = configuration.CashOnDelivery;
        if (bank is null || cash is null || cash.MinimumOrderAmount < 0 || cash.Surcharge < 0 || cash.Surcharge > 100000
            || cash.MaximumOrderAmount < cash.MinimumOrderAmount || cash.MinimumOrderAmount > 999999999
            || cash.Surcharge != decimal.Round(cash.Surcharge, 2)
            || cash.AllowedBranchIds is null || cash.AllowedCities is null || cash.AllowedDeliveryOptions is null || cash.ExcludedProductIds is null
            || cash.AllowedBranchIds.Length > 200 || cash.AllowedCities.Length > 100 || cash.ExcludedProductIds.Length > 500
            || cash.AllowedCities.Any(c => string.IsNullOrWhiteSpace(c) || c.Length > 100)
            || cash.AllowedBranchIds.Any(id => id <= 0) || cash.ExcludedProductIds.Any(id => id <= 0)
            || cash.AllowedDeliveryOptions.Any(o => o is not ("Standard" or "SameDay" or "Scheduled" or "Surprise" or "Pickup")))
            throw ApiException.Invalid("Enter valid COD limits, branches, cities, products and delivery methods.");
        if (bank.Enabled) { RequiredText(bank.BankName, 150, "Bank name"); RequiredText(bank.AccountName, 150, "Account name"); RequiredText(bank.AccountNumber, 100, "Account number"); }
        if (bank.BranchName?.Length > 150 || bank.Instructions?.Length > 1000) throw ApiException.Invalid("Bank details are too long.");
        var json = System.Text.Json.JsonSerializer.Serialize(configuration);
        if (json.Length > 8000) throw ApiException.Invalid("Payment settings are too large.");
        var settings = await db.StoreSettings.FindAsync(1);
        if (settings is null) { settings = new StoreSetting(); db.StoreSettings.Add(settings); }
        settings.PaymentConfigurationJson = json; settings.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(); bankTransfer = bank; cod = cash;
        return configuration;
    }

    public async Task<PaymentOptionsResponse> GetOptionsAsync(int orderId, int userId)
    {
        await LoadConfigurationAsync();
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == orderId && o.UserId == userId)
            ?? throw ApiException.Missing("Order not found.");
        var reason = await CodReasonAsync(order);
        var codFee = await db.Payments.AnyAsync(p => p.OrderId == orderId && p.Status == "Pending" && p.Method == "COD") ? order.CodFee : cod.Surcharge;
        var active = order.Status is not ("Cancelled" or "Delivered") && order.PaymentStatus is not ("Paid" or "ReviewRequired" or "Chargeback");
        return new(active && reason is null, reason ?? (active ? null : "This order cannot accept a payment request."),
            active && bankTransfer.Enabled && !string.IsNullOrWhiteSpace(bankTransfer.BankName)
            && !string.IsNullOrWhiteSpace(bankTransfer.AccountName) && !string.IsNullOrWhiteSpace(bankTransfer.AccountNumber), active && (payHereOptions?.Value.IsConfigured() ?? false),
            order.TotalAmount - order.CodFee + codFee, order.TotalAmount - order.CodFee, codFee);
    }

    private async Task<string?> CodReasonAsync(Order order)
    {
        if (!cod.Enabled) return "Cash on delivery is currently unavailable.";
        var baseTotal = order.TotalAmount - order.CodFee;
        if (baseTotal <= 0 || baseTotal < cod.MinimumOrderAmount || (cod.MaximumOrderAmount is decimal maximum && baseTotal > maximum))
            return "Cash on delivery is unavailable for this order amount.";
        if (cod.AllowedDeliveryOptions.Length > 0 && !cod.AllowedDeliveryOptions.Contains(order.Fulfillment == "Pickup" ? "Pickup" : order.DeliveryOption))
            return "Cash on delivery is unavailable for this delivery method.";
        if (cod.ExcludedProductIds.Length > 0 && await db.OrderItems.AnyAsync(i => i.OrderId == order.Id && cod.ExcludedProductIds.Contains(i.ProductId)))
            return "One or more products in this order do not support cash on delivery.";
        if (cod.AllowedBranchIds.Length > 0 && (!order.BranchId.HasValue || !cod.AllowedBranchIds.Contains(order.BranchId.Value)))
            return "Cash on delivery is unavailable at this branch.";
        if (order.BranchId is int branchId)
        {
            var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == branchId);
            if (branch is null || !branch.IsActive || (order.Fulfillment == "Pickup" ? !branch.AllowPickup : !branch.AllowDelivery))
                return "Cash on delivery is unavailable at this branch.";
        }
        if (order.Fulfillment != "Pickup")
        {
            var address = await db.Addresses.AsNoTracking().SingleOrDefaultAsync(a => a.Id == order.AddressId && a.UserId == order.UserId);
            if (address is null || string.IsNullOrWhiteSpace(address.City)
                || (cod.AllowedCities.Length > 0 && !cod.AllowedCities.Any(c => string.Equals(c.Trim(), address.City.Trim(), StringComparison.OrdinalIgnoreCase))))
                return "Cash on delivery is unavailable for this delivery address.";
        }
        return null;
    }

    public Task<PaymentResponse> SelectCodAsync(int orderId, int userId) =>
        InitiateAsync(userId, new InitiatePaymentRequest { OrderId = orderId, PaymentMethod = "COD" });

    public async Task<PaymentResponse> InitiateAsync(int userId, InitiatePaymentRequest request)
    {
        await LoadConfigurationAsync();
        var method = request.PaymentMethod?.Trim().ToUpperInvariant();
        if (method is "CASHONDELIVERY" or "CASH") method = "COD";
        if (method is not ("COD" or "BANKTRANSFER")) throw ApiException.Invalid("Supported payment methods are COD and BankTransfer. Card payments are not available.");
        if (method == "BANKTRANSFER") await GetBankTransferInstructionsAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await db.Orders.AnyAsync(order => order.Id == request.OrderId && order.UserId == userId))
            throw ApiException.Missing("Order not found.");
        var order = await CommerceLocks.OrderAsync(db, request.OrderId);
        if (order.UserId != userId) throw ApiException.Missing("Order not found.");
        if (order.PaymentStatus is "ReviewRequired" or "Chargeback") throw ApiException.Conflict("This payment needs review before another payment can be requested.");
        if (order.Status is "Cancelled" or "Delivered") throw ApiException.Conflict("This order cannot accept a payment request.");
        if (method == "COD" && await CodReasonAsync(order) is string codReason) throw ApiException.Conflict(codReason);
        var paid = await db.Payments.SingleOrDefaultAsync(payment => payment.OrderId == order.Id && payment.Status == "Paid");
        if (paid is not null) return Map(paid);
        var pending = await db.Payments.SingleOrDefaultAsync(payment => payment.OrderId == order.Id && payment.Status == "Pending");
        var normalizedMethod = method == "BANKTRANSFER" ? "BankTransfer" : "COD";
        if (pending is not null && pending.Method == normalizedMethod)
        {
            if (method == "COD" && order.Status == "Pending")
            {
                order.Status = "Confirmed";
                await db.SaveChangesAsync(); await transaction.CommitAsync();
            }
            var existingClaim = await db.BankTransferClaims.AsNoTracking().SingleOrDefaultAsync(c => c.PaymentId == pending.Id);
            return Map(pending, existingClaim);
        }
        if (pending is not null && await db.BankTransferClaims.AnyAsync(c => c.PaymentId == pending.Id && c.Status == "Submitted"))
            throw ApiException.Conflict("Your bank transfer is awaiting verification. The payment method cannot be changed.");
        var fee = method == "COD" ? cod.Surcharge : 0;
        var total = order.TotalAmount - order.CodFee + fee;
        if ((request.ExpectedAmount.HasValue && request.ExpectedAmount.Value != total)
            || (fee > 0 && !request.ExpectedAmount.HasValue))
            throw ApiException.Conflict("Review and confirm the updated total, including the COD fee, on your order payment page.");
        if (pending is not null) pending.Status = "Cancelled";
        order.TotalAmount = total;
        order.CodFee = fee;
        var settings = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(setting => setting.Id == 1);
        var payment = new Payment { OrderId = order.Id, Amount = order.TotalAmount, Currency = settings?.Currency ?? "LKR",
            Method = normalizedMethod, Status = "Pending" };
        db.Payments.Add(payment);
        order.PaymentStatus = "Pending";
        if (method == "COD" && order.Status == "Pending") order.Status = "Confirmed";
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Map(payment);
    }

    public async Task<PaymentResponse?> GetByOrderAsync(int orderId, int userId)
    {
        var payment = await db.Payments.AsNoTracking().Where(payment => payment.OrderId == orderId && payment.Order.UserId == userId)
            .OrderByDescending(payment => payment.Status == "Paid").ThenByDescending(payment => payment.Id).FirstOrDefaultAsync();
        if (payment is null) return null;
        var claim = await db.BankTransferClaims.AsNoTracking().SingleOrDefaultAsync(c => c.PaymentId == payment.Id);
        return Map(payment, claim);
    }

    public async Task<BankTransferInstructionsResponse> GetBankTransferInstructionsAsync()
    {
        await LoadConfigurationAsync();
        if (!bankTransfer.Enabled || string.IsNullOrWhiteSpace(bankTransfer.BankName)
            || string.IsNullOrWhiteSpace(bankTransfer.AccountName) || string.IsNullOrWhiteSpace(bankTransfer.AccountNumber))
            throw ApiException.Conflict("Bank transfer instructions are unavailable.");
        return new(bankTransfer.BankName, bankTransfer.AccountName, bankTransfer.AccountNumber, bankTransfer.BranchName, bankTransfer.Instructions);
    }

    public async Task<PaymentResponse> SubmitBankReferenceAsync(int orderId, int userId, SubmitBankReferenceRequest request)
        => await SubmitClaimAsync(orderId, userId, request.Reference, null);

    public async Task<PaymentResponse> SubmitProofAsync(int orderId, int userId, BankProofSubmission proof)
    {
        RequiredText(proof.SenderName, 150, "Sender name");
        OptionalNote(proof.Note);
        var today = DateTime.UtcNow.AddHours(5.5).Date;
        if (proof.TransferDate.Date > today || proof.TransferDate.Year < 2000)
            throw ApiException.Invalid("Enter a valid transfer date that is not in the future.");
        var content = proof.Content;
        var extension = Path.GetExtension(proof.FileName).ToLowerInvariant();
        var valid = content.Length is > 8 and <= 5242880 && (proof.ContentType switch
        {
            "image/jpeg" => extension is ".jpg" or ".jpeg" && content[0] == 0xff && content[1] == 0xd8 && content[2] == 0xff,
            "image/png" => extension == ".png" && content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "application/pdf" => extension == ".pdf" && content.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
            _ => false
        });
        if (!valid) throw ApiException.Invalid("Upload a JPG, PNG or PDF receipt up to 5 MB. File contents must match its type.");
        return await SubmitClaimAsync(orderId, userId, string.IsNullOrWhiteSpace(proof.Reference) ? $"ORDER-{orderId}" : proof.Reference, proof);
    }

    public async Task<BankProofFile> GetProofAsync(int paymentId, int userId, bool asAdmin = false)
    {
        if (asAdmin) await RequireAdminAsync(userId);
        var claim = await db.BankTransferClaims.AsNoTracking().SingleOrDefaultAsync(c => c.PaymentId == paymentId
            && (asAdmin || c.Payment.Order.UserId == userId));
        if (claim?.ProofContent is null) throw ApiException.Missing("Payment proof not found.");
        return new(claim.ProofFileName!, claim.ProofContentType!, claim.ProofContent);
    }

    private async Task<PaymentResponse> SubmitClaimAsync(int orderId, int userId, string? customerReference, BankProofSubmission? proof)
    {
        var reference = RequiredText(customerReference, 150, "Reference");
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await db.Orders.AnyAsync(o => o.Id == orderId && o.UserId == userId))
            throw ApiException.Missing("Order not found.");
        var order = await CommerceLocks.OrderAsync(db, orderId);
        if (order.UserId != userId) throw ApiException.Missing("Order not found.");
        if (order.Status is "Cancelled" or "Delivered" || order.PaymentStatus is "Paid" or "ReviewRequired" or "Chargeback"
            || await db.Payments.AnyAsync(p => p.OrderId == orderId && p.Status == "Paid"))
            throw ApiException.Conflict("This order cannot accept a bank reference.");
        var payment = await db.Payments.SingleOrDefaultAsync(p => p.OrderId == orderId && p.Status == "Pending")
            ?? throw ApiException.Conflict("Initiate a bank transfer before submitting a reference.");
        if (payment.Method != "BankTransfer") throw ApiException.Conflict("Payment is not a bank transfer.");
        var claim = await db.BankTransferClaims.SingleOrDefaultAsync(c => c.PaymentId == payment.Id);
        if (claim is { Status: "Submitted" } && claim.CustomerReference == reference
            && (proof is null || claim.ProofContent is not null && claim.ProofContent.AsSpan().SequenceEqual(proof.Content))) return Map(payment, claim);
        if (claim is not null && claim.Status != "Rejected")
            throw ApiException.Conflict("A bank reference has already been submitted.");
        if (claim is null)
        {
            claim = new BankTransferClaim { PaymentId = payment.Id };
            db.BankTransferClaims.Add(claim);
        }
        claim.CustomerReference = reference;
        claim.Status = "Submitted";
        claim.SubmittedAt = DateTime.UtcNow;
        claim.VerifiedTransactionId = null;
        claim.AdminNote = null;
        claim.ReviewedByUserId = null;
        claim.ReviewedAt = null;
        claim.SenderName = proof?.SenderName.Trim();
        claim.TransferDate = proof?.TransferDate.Date;
        claim.CustomerNote = proof?.Note?.Trim();
        claim.ProofFileName = proof is null ? null : $"receipt{Path.GetExtension(proof.FileName).ToLowerInvariant()}";
        claim.ProofContentType = proof?.ContentType;
        claim.ProofContent = proof?.Content;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Map(payment, claim);
    }

    public async Task<PaymentResponse> VerifyBankAsync(int paymentId, int adminId, VerifyBankPaymentRequest request)
    {
        await RequireAdminAsync(adminId);
        var reference = RequiredText(request.BankTransactionId, 150, "Bank transaction ID");
        var note = OptionalNote(request.Note);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var (payment, order) = await LockPaymentAsync(paymentId);
        if (payment.Method != "BankTransfer") throw ApiException.Conflict("Payment is not a bank transfer.");
        RequireExactAmount(request.ConfirmedAmount, payment.Amount);
        var claim = await db.BankTransferClaims.SingleOrDefaultAsync(c => c.PaymentId == paymentId)
            ?? throw ApiException.Conflict("No bank reference has been submitted.");
        if (payment.Status == "Paid" && claim.Status == "Verified" && claim.VerifiedTransactionId == reference)
            return Map(payment);
        await RequirePendingSettlementAsync(payment, order);
        if (claim.Status != "Submitted") throw ApiException.Conflict("Bank reference is not awaiting verification.");
        if (await db.BankTransferClaims.AnyAsync(c => c.PaymentId != paymentId && c.VerifiedTransactionId == reference))
            throw ApiException.Conflict("Bank transaction has already been used.");
        var now = DateTime.UtcNow;
        claim.Status = "Verified";
        claim.VerifiedTransactionId = reference;
        claim.AdminNote = note;
        claim.ReviewedByUserId = adminId;
        claim.ReviewedAt = now;
        payment.TransactionReference = reference;
        MarkPaid(payment, order, now);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw ApiException.Conflict("Bank transaction has already been used.");
        }
        await transaction.CommitAsync();
        return Map(payment);
    }

    public async Task<PaymentResponse> RejectBankAsync(int paymentId, int adminId, RejectBankPaymentRequest request)
    {
        await RequireAdminAsync(adminId);
        var reason = RequiredText(request.Reason, 500, "Reason");
        await using var transaction = await db.Database.BeginTransactionAsync();
        var (payment, order) = await LockPaymentAsync(paymentId);
        if (payment.Method != "BankTransfer") throw ApiException.Conflict("Payment is not a bank transfer.");
        await RequirePendingSettlementAsync(payment, order);
        var claim = await db.BankTransferClaims.SingleOrDefaultAsync(c => c.PaymentId == paymentId)
            ?? throw ApiException.Conflict("No bank reference has been submitted.");
        if (claim.Status != "Submitted") throw ApiException.Conflict("Bank reference is not awaiting verification.");
        claim.Status = "Rejected";
        claim.AdminNote = reason;
        claim.ReviewedByUserId = adminId;
        claim.ReviewedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Map(payment);
    }

    public async Task<PaymentResponse> ConfirmCodAsync(int paymentId, int adminId, ConfirmCodPaymentRequest request)
    {
        await RequireAdminAsync(adminId);
        var note = OptionalNote(request.Note);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var (payment, order) = await LockPaymentAsync(paymentId);
        if (payment.Method != "COD") throw ApiException.Conflict("Payment is not COD.");
        RequireExactAmount(request.CollectedAmount, payment.Amount);
        var collection = await db.CodCollections.SingleOrDefaultAsync(c => c.PaymentId == paymentId);
        if (payment.Status == "Paid" && collection?.CollectedAmount == request.CollectedAmount) return Map(payment);
        await RequirePendingSettlementAsync(payment, order);
        if (order.Status != "Delivered") throw ApiException.Conflict("COD can only be collected after delivery or pickup completion.");
        if (collection is not null) throw ApiException.Conflict("COD collection has already been recorded.");
        var now = DateTime.UtcNow;
        db.CodCollections.Add(new CodCollection
        {
            PaymentId = paymentId, CollectedAmount = request.CollectedAmount,
            CollectedByUserId = adminId, CollectedAt = now, Note = note
        });
        MarkPaid(payment, order, now);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Map(payment);
    }

    public async Task<List<AdminPaymentResponse>> GetPendingPaymentsAsync() =>
        await PendingQuery().Select(item => item.Payment).ToListAsync();

    public async Task<PendingPaymentsResponse> GetPendingPaymentsAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            throw ApiException.Invalid("Page must be positive and page size must be between 1 and 100.");
        var query = PendingQuery();
        var count = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new(items, count, page, pageSize);
    }

    private IQueryable<PendingPaymentResponse> PendingQuery() =>
        from payment in db.Payments.AsNoTracking()
        join order in db.Orders.AsNoTracking() on payment.OrderId equals order.Id
        join user in db.Users.AsNoTracking() on order.UserId equals user.Id
        join claim in db.BankTransferClaims.AsNoTracking() on payment.Id equals claim.PaymentId into claims
        from claim in claims.DefaultIfEmpty()
        where payment.Status == "Pending" && (payment.Method == "COD" || payment.Method == "BankTransfer")
            && order.Status != "Cancelled" && order.PaymentStatus != "Paid"
            && !db.Payments.Any(p => p.OrderId == order.Id && p.Status == "Paid")
        orderby payment.CreatedAt descending, payment.Id descending
        select new PendingPaymentResponse(
            new AdminPaymentResponse(payment.Id, payment.OrderId, user.FullName, payment.Amount, payment.Currency,
                payment.Method, payment.Status, payment.TransactionReference, payment.CreatedAt, payment.PaidAt),
            claim == null ? null : claim.Status, claim == null ? null : claim.CustomerReference,
            claim == null ? null : claim.SubmittedAt, claim == null ? null : claim.AdminNote,
            claim == null ? null : claim.SenderName, claim == null ? null : claim.TransferDate,
            claim == null ? null : claim.CustomerNote, claim == null ? null : claim.ProofFileName);

    private async Task RequireAdminAsync(int adminId)
    {
        if (!await db.Users.AnyAsync(u => u.Id == adminId && u.IsActive && u.Role == "Admin"))
            throw new ApiException(StatusCodes.Status403Forbidden, "An active Admin account is required.");
    }

    private async Task<(Payment Payment, Order Order)> LockPaymentAsync(int paymentId)
    {
        var orderId = await db.Payments.Where(p => p.Id == paymentId).Select(p => (int?)p.OrderId).SingleOrDefaultAsync()
            ?? throw ApiException.Missing("Payment not found.");
        var order = await CommerceLocks.OrderAsync(db, orderId);
        var payment = await db.Payments.SingleAsync(p => p.Id == paymentId);
        return (payment, order);
    }

    private async Task RequirePendingSettlementAsync(Payment payment, Order order)
    {
        if (payment.Status != "Pending" || order.Status == "Cancelled" || order.PaymentStatus is "Paid" or "ReviewRequired" or "Chargeback"
            || await db.Payments.AnyAsync(p => p.OrderId == order.Id && p.Status == "Paid"))
            throw ApiException.Conflict("This payment cannot be reconciled.");
        if (payment.Amount != order.TotalAmount) throw ApiException.Conflict("Payment amount no longer matches the order total.");
    }

    private static void MarkPaid(Payment payment, Order order, DateTime now)
    {
        payment.Status = "Paid";
        payment.PaidAt = now;
        order.PaymentStatus = "Paid";
        if (order.Status == "Pending") order.Status = "Confirmed";
    }

    private static void RequireExactAmount(decimal amount, decimal expected)
    {
        if (amount <= 0 || amount != expected) throw ApiException.Invalid("Amount must exactly match the payment total.");
    }

    private static string RequiredText(string? value, int maxLength, string name)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > maxLength)
            throw ApiException.Invalid($"{name} is required and must be at most {maxLength} characters.");
        return trimmed;
    }

    private static string? OptionalNote(string? value)
    {
        var note = value?.Trim();
        if (note?.Length > 500) throw ApiException.Invalid("Note must be at most 500 characters.");
        return string.IsNullOrEmpty(note) ? null : note;
    }

    private static PaymentResponse Map(Payment payment, BankTransferClaim? claim = null) => new()
    { PaymentId = payment.Id, OrderId = payment.OrderId, Amount = payment.Amount, Currency = payment.Currency, Method = payment.Method, Status = payment.Status,
      BankClaimStatus = claim?.Status, RejectionReason = claim?.Status == "Rejected" ? claim.AdminNote : null, ProofFileName = claim?.ProofFileName,
      SenderName = claim?.SenderName, TransferDate = claim?.TransferDate, CustomerReference = claim?.CustomerReference, SubmittedAt = claim?.SubmittedAt };

}
