
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Orders;

public sealed class CreateOrderRequest
{
    [Range(1, int.MaxValue)]
    public int AddressId { get; init; }
    [Range(1, int.MaxValue)] public int? BranchId { get; init; }

    public DateTime? RequestedDeliveryAt { get; init; }

    [RegularExpression("^(Standard|SameDay|Scheduled|Surprise)$")]
    public string? DeliveryOption { get; init; }

    [MaxLength(1000)]
    public string? CustomerNote { get; init; }

    [MaxLength(50)]
    public string? CouponCode { get; init; }
}
