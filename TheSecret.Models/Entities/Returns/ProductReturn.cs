
namespace TheSecret.API.Models.Returns;

public enum ReturnStatus
{
    Requested,
    UnderReview,
    Approved,
    Rejected,
    PickupScheduled,
    Collected,
    Inspected,
    RefundPending,
    Refunded,
    ReplacementPending,
    Completed,
    Cancelled
}

public enum ReturnReason
{
    Damaged,
    WrongItem,
    Defective,
    ChangeOfMind,
    Other
}

public enum ReturnResolution
{
    None,
    FullRefund,
    PartialRefund,
    Replacement,
    NoRefund
}

public enum ReturnRefundStatus
{
    NotRequired,
    Pending,
    Processing,
    Paid,
    Failed
}

public class ProductReturn
{
    public int Id { get; set; }

    public string ReturnNumber { get; set; } = "";

    public int OrderId { get; set; }
    public string CustomerId { get; set; } = "";

    public ReturnReason Reason { get; set; }
    public string Description { get; set; } = "";

    public ReturnStatus Status { get; set; }
        = ReturnStatus.Requested;

    public ReturnResolution Resolution { get; set; }
        = ReturnResolution.None;

    public ReturnRefundStatus RefundStatus { get; set; }
        = ReturnRefundStatus.NotRequired;

    public decimal RefundAmount { get; set; }

    public string? AdminNotes { get; set; }
    public string? RejectionReason { get; set; }
    public string? ReviewedBy { get; set; }

    public string? PickupAddress { get; set; }
    public string? DeliveryPersonId { get; set; }
    public DateTime? PickupScheduledAt { get; set; }
    public DateTime? CollectedAt { get; set; }

    public DateTime? DeliveredAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime? InspectedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public string? InspectionNotes { get; set; }
    public string? RefundReference { get; set; }

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; }
        = DateTime.UtcNow;

    public bool IsDeleted { get; set; } = false;

    public List<ReturnItem> Items { get; set; } = new();
    public List<ReturnStatusHistory> History { get; set; } = new();
}
