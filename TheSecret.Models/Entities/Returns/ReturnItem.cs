
namespace TheSecret.API.Models.Returns;

public class ReturnItem
{
    public int Id { get; set; }

    public int ProductReturnId { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public ProductReturn ProductReturn { get; set; } = null!;

    public int OrderItemId { get; set; }
    public int ProductId { get; set; }

    public string ProductName { get; set; } = "";

    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    // Snapshot of the policy at request time
    public bool AllowsReplacement { get; set; }
    public bool AllowsPartialRefund { get; set; }
    public bool RequiresPickup { get; set; }
    public int AllowedReturnDays { get; set; }

    public string? ConditionNotes { get; set; }

    // Store image URLs in JSON
    public string EvidenceImagesJson { get; set; } = "[]";
}


