
using System.ComponentModel.DataAnnotations;
using TheSecret.API.Models.Returns;

namespace TheSecret.API.DTOs.Returns;

public record SaveReturnPolicyDto(
    ReturnPolicyScope Scope,
    int TargetId,
    bool IsReturnable,
    [property: Range(0, 365)] int ReturnDays,
    bool AllowDamaged,
    bool AllowWrongItem,
    bool AllowDefective,
    bool AllowChangeOfMind,
    bool RequiresImages,
    bool RequiresPickup,
    bool AllowReplacement,
    bool AllowPartialRefund,
    string? PolicyDescription,
    bool IsActive
);

public record CreateReturnItemDto(
    [property: Range(1, int.MaxValue)] int OrderItemId,
    [property: Range(1, int.MaxValue)] int Quantity,
    List<string> EvidenceImages
);

public record CreateReturnDto(
    [property: Range(1, int.MaxValue)] int OrderId,
    ReturnReason Reason,
    [property: Required, MinLength(10), MaxLength(2000)] string Description,
    [property: Required, MinLength(1), MaxLength(100)] List<CreateReturnItemDto> Items
);

public record ReviewReturnDto(
    bool Approve,
    [property: Required] string Notes
);

public record ReturnInspectionDto(
    [property: Required] string InspectionNotes,
    ReturnResolution Resolution,
    [property: Range(0, double.MaxValue)] decimal RefundAmount
);

public record ReturnPickupDto(
    [property: Required] string DeliveryPersonId,
    [property: Required] string PickupAddress,
    DateTime ScheduledAt
);

public record ReturnRefundDto(
    [property: Required] string PaymentReference,
    [property: Required] string VerificationNotes
);

public record ReturnStatusDto(
    ReturnStatus Status,
    string? Notes
);

public record UpdateReturnDetailsDto(
    ReturnReason Reason,
    [property: Required, MinLength(10), MaxLength(2000)] string Description,
    Dictionary<int, List<string>> EvidenceImages
);

