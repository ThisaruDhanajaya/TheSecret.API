
using System.Net;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Configuration;
using TheSecret.Models.DTOs.Email;
using TheSecret.Models.Entities;
using TheSecret.Data.Context;

namespace TheSecret.Services.Implementations;

public sealed class EmailService : IEmailService
{
    private readonly ApplicationDbContext _db;
    private readonly EmailSettings _settings;

    public EmailService(
        ApplicationDbContext db,
        IOptions<EmailSettings> options)
    {
        _db = db;
        _settings = options.Value;
    }

    public async Task<EmailLog> SendAsync(
        SendEmailRequest request,
        CancellationToken ct = default)
    {
        var log = new EmailLog
        {
            RecipientEmail = request.To,
            Subject = request.Subject,
            Body = request.Body,
            Status = "Pending"
        };

        _db.Set<EmailLog>().Add(log);
        await _db.SaveChangesAsync(ct);

        try
        {
            if (string.IsNullOrWhiteSpace(_settings.Host) || _settings.Port is < 1 or > 65535 || string.IsNullOrWhiteSpace(_settings.FromEmail))
                throw new InvalidOperationException("SMTP configuration is incomplete.");
            using var message = new MailMessage
            {
                From = new MailAddress(
                    _settings.FromEmail,
                    _settings.FromName),
                Subject = request.Subject,
                Body = request.Body,
                IsBodyHtml = false
            };

            message.To.Add(request.To);

            using var client = new SmtpClient(
                _settings.Host,
                _settings.Port)
            {
                Credentials = new NetworkCredential(
                    _settings.Username,
                    _settings.Password),
                EnableSsl = _settings.EnableSsl
            };

            await client.SendMailAsync(message, ct);

            log.Status = "Sent";
            log.SentAt = DateTime.UtcNow;
        }
        catch (Exception ex) when (ex is SmtpException or FormatException or ArgumentException or InvalidOperationException or OperationCanceledException)
        {
            log.Status = "Failed";
            log.ErrorMessage = ex is OperationCanceledException ? "Email sending was cancelled." : "SMTP delivery failed. Check the server configuration.";
        }

        await _db.SaveChangesAsync(CancellationToken.None);

        return log;
    }

    public async Task<List<EmailLogResponse>> GetHistoryAsync(
        CancellationToken ct = default)
    {
        return await _db.Set<EmailLog>()
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .Select(x => new EmailLogResponse
            {
                Id = x.Id,
                RecipientEmail = x.RecipientEmail,
                Subject = x.Subject,
                Status = x.Status,
                ErrorMessage = x.ErrorMessage,
                CreatedAt = x.CreatedAt,
                SentAt = x.SentAt
            })
            .ToListAsync(ct);
    }
}
