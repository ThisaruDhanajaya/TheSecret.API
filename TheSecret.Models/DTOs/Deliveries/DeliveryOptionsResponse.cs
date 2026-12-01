namespace TheSecret.Models.DTOs.Deliveries;

public sealed record DeliveryOptionResponse(string Option, DateTime EarliestDeliveryAt,
    IReadOnlyList<DateTime> AvailableSlots, DateOnly? DeliveryDateFrom = null, DateOnly? DeliveryDateTo = null,
    int? MinimumDeliveryDays = null, int? MaximumDeliveryDays = null);

public sealed record DeliveryOptionsResponse(string TimeZoneId, DateOnly Date,
    IReadOnlyList<DeliveryOptionResponse> Options, string? Message);

public sealed record DeliveryPolicyResponse(string Scope, int Id, string InheritedFrom, bool HasOverride,
    TheSecret.Models.Entities.DeliveryPolicy Policy);
