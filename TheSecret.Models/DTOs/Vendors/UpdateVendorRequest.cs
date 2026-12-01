namespace TheSecret.Models.DTOs.Vendors;
public sealed class UpdateVendorRequest : CreateVendorRequest
{
    public bool IsActive { get; set; } = true;
}
