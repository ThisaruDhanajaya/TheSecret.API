using System.ComponentModel.DataAnnotations;
namespace TheSecret.Models.Entities;
public class CakeRequest
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int? CakeDesignId { get; set; }
    [MaxLength(150)] public string? DesignName { get; set; }
    [MaxLength(100)] public string CakeType { get; set; } = "Custom";
    public decimal? StartingPrice { get; set; }
    public int? OrderId { get; set; }
    [MaxLength(100)] public string Size { get; set; } = "";
    [MaxLength(100)] public string Flavor { get; set; } = "";
    [MaxLength(500)] public string? Message { get; set; }
    [MaxLength(30)] public string ContactNumber { get; set; } = "";
    public DateTime DeliveryDate { get; set; }
    public string ReferenceImagesJson { get; set; } = "[]";
    [MaxLength(30)] public string Status { get; set; } = "Requested";
    public decimal? QuotedPrice { get; set; }
    [MaxLength(2000)] public string? AdminNotes { get; set; }
    public int? ReviewedById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
