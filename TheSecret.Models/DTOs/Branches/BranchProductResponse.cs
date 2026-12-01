namespace TheSecret.Models.DTOs.Branches;

public sealed record BranchProductResponse(int Id, int BranchId, string BranchName, string BranchCode,
    string City, string Address, int ProductId, string ProductName, int StockQuantity,
    int ReservedQuantity, int AvailableStockQuantity, bool IsAvailable, bool AllowPickup,
    bool AllowHomeDelivery, int PreparationHours);
