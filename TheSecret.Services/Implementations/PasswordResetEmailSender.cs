using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

// Reset links must never be stored in the Admin email-history table.
public sealed class PasswordResetEmailSender(IOptions<EmailSettings> options) : IPasswordResetEmailSender
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.Host)
        && options.Value.Port is >= 1 and <= 65535
        && MailAddress.TryCreate(options.Value.FromEmail, out _);

    public async Task SendAsync(string email, string resetLink, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var message = new MailMessage
        {
            From = new MailAddress(settings.FromEmail, settings.FromName),
            Subject = "Reset your The Secret password",
            Body = $"You requested a new password for your The Secret account.\n\nOpen this link to choose a new password:\n{resetLink}\n\nThis link expires in 30 minutes and can be used once. If you did not request this, you can ignore this email.",
            IsBodyHtml = false
        };
        message.To.Add(email);
        using var client = new SmtpClient(settings.Host, settings.Port)
        {
            Credentials = new NetworkCredential(settings.Username, settings.Password),
            EnableSsl = settings.EnableSsl
        };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        await client.SendMailAsync(message, deadline.Token);
    }
}
