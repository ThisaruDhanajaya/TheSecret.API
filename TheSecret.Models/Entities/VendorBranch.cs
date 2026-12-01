
namespace TheSecret.Models.Entities;

public class VendorBranch
{
    public int Id { get; set; }

    public int VendorId { get; set; }
    public Vendor Vendor { get; set; } = null!;

    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;

    public bool IsActive { get; set; } = true;
}
