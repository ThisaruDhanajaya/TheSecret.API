
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class CouponRedemption
{
    public int Id { get; set; }

    public int CouponId { get; set; }
    public Coupon Coupon { get; set; } = null!;

    public int UserId { get; set; }

    [Required, MaxLength(32)]
    public string SessionVersion { get; set; } = string.Empty;

    public decimal DiscountAmount { get; set; }

    public int OrderId { get; set; }

    public DateTime RedeemedAt { get; set; } =
        DateTime.UtcNow;
}
