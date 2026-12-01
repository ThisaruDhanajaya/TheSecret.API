using System.Security.Claims;
using TheSecret.Models.DTOs.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Services.Interfaces;
using TheSecret.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace TheSecret.API.Controllers;

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/payments")]
public sealed class AdminPaymentsController(IAdminDirectoryService service, IPaymentService payments, ApplicationDbContext db) : ControllerBase
{
    private int AdminId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : throw new ApiException(401, "Invalid user.");

    [HttpGet("{paymentId:int}/details")]
    public async Task<IActionResult> Details(int paymentId)
    {
        var result = await (from p in db.Payments.AsNoTracking()
            join o in db.Orders.AsNoTracking() on p.OrderId equals o.Id
            join u in db.Users.AsNoTracking() on o.UserId equals u.Id
            join c in db.BankTransferClaims.AsNoTracking() on p.Id equals c.PaymentId into claims
            from c in claims.DefaultIfEmpty()
            where p.Id == paymentId
            select new PendingPaymentResponse(new AdminPaymentResponse(p.Id, p.OrderId, u.FullName, p.Amount, p.Currency,
                p.Method, p.Status, p.TransactionReference, p.CreatedAt, p.PaidAt),
                c == null ? null : c.Status, c == null ? null : c.CustomerReference,
                c == null ? null : c.SubmittedAt, c == null ? null : c.AdminNote,
                c == null ? null : c.SenderName, c == null ? null : c.TransferDate,
                c == null ? null : c.CustomerNote, c == null ? null : c.ProofFileName)).SingleOrDefaultAsync();
        Response.Headers.CacheControl = "no-store";
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("settings")]
    public async Task<IActionResult> Settings() => Ok(await payments.GetConfigurationAsync(AdminId));

    [HttpPut("settings")]
    public async Task<IActionResult> SaveSettings(PaymentConfiguration configuration) => Ok(await payments.UpdateConfigurationAsync(AdminId, configuration));

    [HttpGet("{paymentId:int}/proof")]
    public async Task<IActionResult> Proof(int paymentId)
    {
        var file = await payments.GetProofAsync(paymentId, AdminId, true);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpPost("{paymentId:int}/verify-bank")]
    public async Task<IActionResult> VerifyBank(int paymentId, VerifyBankPaymentRequest request) => Ok(await payments.VerifyBankAsync(paymentId, AdminId, request));
    [HttpPost("{paymentId:int}/reject-bank")]
    public async Task<IActionResult> RejectBank(int paymentId, RejectBankPaymentRequest request) => Ok(await payments.RejectBankAsync(paymentId, AdminId, request));
    [HttpPost("{paymentId:int}/confirm-cod")]
    public async Task<IActionResult> ConfirmCod(int paymentId, ConfirmCodPaymentRequest request) => Ok(await payments.ConfirmCodAsync(paymentId, AdminId, request));
    [HttpGet("pending")]
    public async Task<IActionResult> Pending(CancellationToken cancellationToken, [FromQuery] int page = 1, [FromQuery] int pageSize = 25) =>
        Ok(await payments.GetPendingPaymentsAsync(page, pageSize, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await service.PaymentsAsync(cancellationToken));
}
