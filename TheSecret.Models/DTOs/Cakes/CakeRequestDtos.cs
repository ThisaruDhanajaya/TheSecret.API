using System.ComponentModel.DataAnnotations;
namespace TheSecret.Models.DTOs.Cakes;
public class CreateCakeRequestDto
{
    public int? CakeDesignId { get; set; }
    [Required, MaxLength(100)] public string CakeType { get; set; } = "Custom";
    [Required, MaxLength(100)] public string Size { get; set; } = "";
    [Required, MaxLength(100)] public string Flavor { get; set; } = "";
    [MaxLength(500)] public string? Message { get; set; }
    [Required, Phone, MaxLength(30)] public string ContactNumber { get; set; } = "";
    public DateTime DeliveryDate { get; set; }
    [Required, MaxLength(10)] public List<string> ReferenceImages { get; set; } = new();
}
public class SaveCakeDesignDto
{
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    [Required, MaxLength(100)] public string CakeType { get; set; } = "Birthday";
    [Required, MaxLength(100)] public string Size { get; set; } = "1 kg";
    [Required, MaxLength(100)] public string Flavor { get; set; } = "Chocolate";
    [MaxLength(2000)] public string? Description { get; set; }
    [MaxLength(500)] public string? ImageUrl { get; set; }
    [Range(0.01,10000000)] public decimal StartingPrice { get; set; }
    public bool IsActive { get; set; } = true;
}
public record CustomOrderCheckoutDto([Range(1,int.MaxValue)] int AddressId, int? BranchId, DateTime? RequestedDeliveryAt);
public record ReviewGiftBoxDto(bool Approve, [Required, MaxLength(2000)] string Notes);
public record ReviewCakeRequestDto(bool Approve, [Range(0.01, 10000000)] decimal? QuotedPrice, [Required, MaxLength(2000)] string Notes);
