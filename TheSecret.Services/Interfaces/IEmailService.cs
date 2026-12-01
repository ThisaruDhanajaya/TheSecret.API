
using TheSecret.Models.DTOs.Email;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public interface IEmailService
{
    Task<EmailLog> SendAsync(
        SendEmailRequest request,
        CancellationToken ct = default);

    Task<List<EmailLogResponse>> GetHistoryAsync(
        CancellationToken ct = default);
}
