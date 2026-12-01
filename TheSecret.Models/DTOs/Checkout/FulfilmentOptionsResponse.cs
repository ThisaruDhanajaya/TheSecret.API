namespace TheSecret.Models.DTOs.Checkout;

public sealed class FulfilmentOptionsResponse
{
    public string? CustomerDistrict { get; init; }
    public int? RecommendedBranchId { get; init; }
    public BranchFulfilmentDto? RecommendedBranch { get; init; }
    public List<BranchFulfilmentDto> EligibleBranches { get; init; } = [];
    public List<BranchPickupDto> PickupBranches { get; init; } = [];
    public int? RecommendedPickupBranchId { get; init; }
    public string? Message { get; init; }
}

public sealed class BranchFulfilmentDto
{
    public int BranchId { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string? District { get; set; }
    public bool IsSameDistrict { get; set; }
    public string City { get; set; } = "";
    public string Address { get; set; } = "";
    public decimal? DistanceKm { get; set; }
    public bool IsRecommended { get; set; }
    public List<ServiceDeliveryOptionDto> Services { get; set; } = [];
}

public sealed class ServiceDeliveryOptionDto
{
    public string ServiceType { get; set; } = "";
    public bool IsEligible { get; set; }
    public decimal Fee { get; set; }
    public string PricingMethod { get; set; } = "";
    public DateTime? EarliestDeliveryAt { get; set; }
    public DateOnly? DeliveryDateFrom { get; set; }
    public DateOnly? DeliveryDateTo { get; set; }
    public int? MinimumDeliveryDays { get; set; }
    public int? MaximumDeliveryDays { get; set; }
    public List<DateTime> AvailableSlots { get; set; } = [];
    public string? Reason { get; set; }
}

public sealed class BranchPickupDto
{
    public int BranchId { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string? District { get; set; }
    public bool IsSameDistrict { get; set; }
    public string City { get; set; } = "";
    public string Address { get; set; } = "";
    public decimal? DistanceKm { get; set; }
    public bool IsRecommended { get; set; }
    public decimal Fee { get; set; } = 0m;
    public int PreparationHours { get; set; }
    public DateTime? EarliestPickupAt { get; set; }
    public bool IsEligible { get; set; } = true;
    public string? Reason { get; set; }
}
