using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Marketing;

public sealed class BannerStatusRequest
{
    [Required]
    public bool? IsActive { get; init; }
}
