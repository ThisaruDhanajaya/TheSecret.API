
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Vendors;

public sealed class AssignVendorProductRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(0, double.MaxValue)]
    public decimal PurchasePrice { get; set; }

    [Range(0, int.MaxValue)]
    public int? LeadTimeDays { get; set; }
}
