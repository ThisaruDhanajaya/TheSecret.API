
namespace TheSecret.Models.Entities;

public class OrderItem
{
    public int Id { get; set; }

    public int OrderId { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public Order Order { get; set; } = null!;

    public int ProductId { get; set; }
    // Seller at checkout; later product transfers must not move historical sales.
    public int? SellerVendorId { get; set; }
    public int? ProductVariantId { get; set; }
    public int? BranchProductId { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public BranchProduct? BranchProduct { get; set; }

    public string ProductName { get; set; } = "";

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal LineTotal { get; set; }

    public string? CustomizationDetails { get; set; }
}
