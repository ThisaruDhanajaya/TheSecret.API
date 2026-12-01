
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Coupons;

public sealed class ValidateCouponRequest
{
    [Required, MaxLength(50)]
    public string Code { get; init; } = "";
}
