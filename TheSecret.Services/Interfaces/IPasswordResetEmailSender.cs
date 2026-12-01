namespace TheSecret.Services.Interfaces;

public interface IPasswordResetEmailSender
{
    bool IsConfigured { get; }
    Task SendAsync(string email, string resetLink, CancellationToken cancellationToken);
}
