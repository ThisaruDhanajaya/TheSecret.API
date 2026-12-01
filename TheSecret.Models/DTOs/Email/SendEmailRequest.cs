
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Email;

public sealed class SendEmailRequest
{
    [Required, EmailAddress]
    public string To { get; set; } = "";

    [Required, MaxLength(200)]
    public string Subject { get; set; } = "";

    [Required]
    public string Body { get; set; } = "";
}
