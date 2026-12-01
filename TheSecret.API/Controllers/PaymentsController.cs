using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheSecret.Models.DTOs.Payments;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Controllers;

[ApiController, Authorize, Route("api/payments")]
public sealed class PaymentsController(IPaymentService service, ICardPaymentProvider cardProvider) : ControllerBase
{
    [HttpGet("card/configuration"), Authorize(Roles = "Customer")]
    public IActionResult CardConfiguration() => Ok(new CardProviderConfiguration("PayHere", cardProvider.IsConfigured, cardProvider.SupportedNetworks));

    [AllowAnonymous, HttpPost("payhere/notify"), Consumes("application/x-www-form-urlencoded"), RequestSizeLimit(16384)]
    public async Task<IActionResult> PayHereNotification()
    {
        var form = await Request.ReadFormAsync(HttpContext.RequestAborted);
        var fields = new Dictionary<string, string>();
        foreach (var name in new[] { "merchant_id", "order_id", "payment_id", "payhere_amount", "payhere_currency", "status_code", "md5sig" })
        {
            if (form[name].Count != 1) throw ApiException.Invalid("Invalid payment notification.");
            fields[name] = form[name].ToString();
        }
        // Ignore optional card_no/card_expiry fields; no card data is persisted.
        await cardProvider.HandleNotificationAsync(fields);
        return Ok();
    }
    [HttpPost("card/session"), Authorize(Roles = "Customer")]
    public async Task<IActionResult> CardSession(CardSessionRequest request)
    {
        var options = await service.GetOptionsAsync(request.OrderId, UserId);
        if (options.BankTransferTotal != request.ExpectedAmount)
            throw ApiException.Conflict("The order total changed. Refresh your order before paying.");
        if (!options.CardAllowed || !cardProvider.IsConfigured)
            throw ApiException.Conflict("Card checkout is unavailable until a hosted payment provider is configured.");
        return Ok(await cardProvider.CreateSessionAsync(request, UserId));
    }
    [HttpPost("orders/{orderId:int}/proof"), Authorize(Roles = "Customer")]
    [RequestSizeLimit(5 * 1024 * 1024 + 16384)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5 * 1024 * 1024 + 16384)]
    public async Task<IActionResult> SubmitProof(int orderId, [FromForm] PaymentProofForm form)
    {
        if (form.File.Length is <= 0 or > 5 * 1024 * 1024)
            throw ApiException.Invalid("Upload a receipt up to 5 MB.");
        using var buffer = new MemoryStream();
        await form.File.CopyToAsync(buffer, HttpContext.RequestAborted);
        return Ok(await service.SubmitProofAsync(orderId, UserId, new(form.SenderName, form.TransferDate,
            form.Reference, form.Note, form.File.FileName, form.File.ContentType, buffer.ToArray())));
    }

    [HttpGet("{paymentId:int}/proof"), Authorize(Roles = "Customer")]
    public async Task<IActionResult> Proof(int paymentId)
    {
        var file = await service.GetProofAsync(paymentId, UserId);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }
    [HttpGet("orders/{orderId:int}/options"), Authorize(Roles = "Customer")]
    public async Task<IActionResult> Options(int orderId) => Ok(await service.GetOptionsAsync(orderId, UserId));
    [HttpPost("orders/{orderId:int}/bank-reference"), Authorize(Roles = "Customer")]
    public async Task<IActionResult> SubmitBankReference(int orderId, SubmitBankReferenceRequest request) =>
        Ok(await service.SubmitBankReferenceAsync(orderId, UserId, request));

    [HttpGet("bank-transfer/instructions"), Authorize(Roles = "Customer")]
    public async Task<IActionResult> BankInstructions() => Ok(await service.GetBankTransferInstructionsAsync());

    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Starts COD or bank transfer payment; card payments are not available.</summary>
    [HttpPost("initiate")]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Initiate(InitiatePaymentRequest request) => Ok(await service.InitiateAsync(UserId, request));

    [HttpPost("orders/{orderId:int}/cod")]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Cod(int orderId) => Ok(await service.SelectCodAsync(orderId, UserId));

    [HttpGet("orders/{orderId:int}")]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Get(int orderId)
    {
        var payment = await service.GetByOrderAsync(orderId, UserId);
        return payment is null ? NotFound() : Ok(payment);
    }
}

public sealed class PaymentProofForm
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(150)]
    public string SenderName { get; set; } = "";
    public DateTime TransferDate { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(150)] public string? Reference { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(500)] public string? Note { get; set; }
    [System.ComponentModel.DataAnnotations.Required] public IFormFile File { get; set; } = null!;
}
