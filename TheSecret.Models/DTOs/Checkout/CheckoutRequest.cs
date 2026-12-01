using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Checkout;

public sealed class CheckoutRequest : IValidatableObject
{
    public Guid RequestId { get; init; }
    [Range(1, int.MaxValue)] public int? ProductId { get; init; }
    [Range(1, int.MaxValue)] public int? ProductVariantId { get; init; }
    [Range(1, 100)] public int Quantity { get; init; } = 1;
    public bool FromCart { get; init; }
    [MaxLength(1000)] public List<CheckoutCartItem>? CartItems { get; init; }
    [Required, RegularExpression("^(Gift|Self|Pickup)$")] public string Fulfillment { get; init; } = "Self";
    public int? AddressId { get; init; }
    [Range(1, int.MaxValue)] public int? BranchId { get; init; }
    [MaxLength(50)] public string? PickupLocationId { get; init; }
    [Required, MaxLength(100)] public string RecipientName { get; init; } = "";
    [Required, Phone, MaxLength(20)] public string PhoneNumber { get; init; } = "";
    [MaxLength(500)] public string? GiftMessage { get; init; }
    [MaxLength(500)] public string? CustomerNote { get; init; }
    public DateTime? RequestedDeliveryAt { get; init; }
    [RegularExpression("^(Standard|SameDay|Scheduled|Surprise)$")]
    public string? DeliveryOption { get; init; }
    [Range(typeof(decimal), "0", "999999999")] public decimal ExpectedTotal { get; init; }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (FromCart && (ProductId.HasValue || CartItems is null || CartItems.Count == 0))
            yield return new ValidationResult("Review the items in your cart before checkout.");
        if (!FromCart && !ProductId.HasValue)
            yield return new ValidationResult("Choose a product or checkout your cart.");
    }
}

public sealed class CheckoutCartItem
{
    [Range(1, int.MaxValue)] public int? ProductVariantId { get; init; }
    [Range(1, int.MaxValue)] public int ProductId { get; init; }
    [Range(1, 100)] public int Quantity { get; init; }
}
