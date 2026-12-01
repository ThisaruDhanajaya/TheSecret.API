using System.Text.Json.Serialization;

namespace TheSecret.Models.Entities;

public sealed class BranchProduct
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    [JsonIgnore] public Branch Branch { get; set; } = null!;
    public int ProductId { get; set; }
    [JsonIgnore] public Product Product { get; set; } = null!;
    // Physical units include units reserved by uncompleted orders.
    public int StockQuantity { get; set; }
    public int ReservedQuantity { get; set; }
    public int AvailableStockQuantity => StockQuantity - ReservedQuantity;
    public bool IsAvailable { get; set; } = true;
    public bool AllowPickup { get; set; } = true;
    public bool AllowHomeDelivery { get; set; } = true;
    public int PreparationHours { get; set; }
}
