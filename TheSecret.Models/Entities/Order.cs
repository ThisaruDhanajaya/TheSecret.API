
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public class Order
{
    public int Id { get; set; }

    public int UserId { get; set; }

    [Required, MaxLength(32)]
    public string SessionVersion { get; set; } = string.Empty;

    public int AddressId { get; set; }
    public int? BranchId { get; set; }
    [MaxLength(100)] public string? BranchName { get; set; }
    [MaxLength(30)] public string? BranchCode { get; set; }
    [MaxLength(200)] public string? BranchAddress { get; set; }
    [Required, MaxLength(20)] public string Fulfillment { get; set; } = "Delivery";

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime? RequestedDeliveryAt { get; set; }

    [Required, MaxLength(20)]
    public string DeliveryOption { get; set; } = "Standard";

    public string Status { get; set; } = "Pending";

    public string PaymentStatus { get; set; } = "Pending";
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public TheSecret.Models.DTOs.Orders.CustomerPaymentSummary? PaymentSummary { get; set; }

    public decimal Subtotal { get; set; }

    public decimal DeliveryFee { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.Column(TypeName = "decimal(18,2)")]
    public decimal CodFee { get; set; }
    public decimal? DeliveryDistanceKm { get; set; }
    public int? DeliveryRuleId { get; set; }

    public decimal DiscountAmount { get; set; }

    [MaxLength(50)]
    public string? CouponCode { get; set; }

    public decimal TotalAmount { get; set; }

    public string? CustomerNote { get; set; }

    public List<OrderItem> Items { get; set; } = new();
}
