
using System.ComponentModel.DataAnnotations.Schema;

namespace TheSecret.Models.Entities;

public class VendorProduct
{
    public int Id { get; set; }

    public int VendorId { get; set; }
    public Vendor Vendor { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    [Column(TypeName = "decimal(18,2)")]
    public decimal PurchasePrice { get; set; }

    public bool IsAvailable { get; set; } = true;

    public int? LeadTimeDays { get; set; }
}
