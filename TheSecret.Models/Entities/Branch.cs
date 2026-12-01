using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public sealed class Branch
{
    public int Id { get; set; }
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    [Required, MaxLength(30)] public string Code { get; set; } = "";
    [MaxLength(100)] public string? District { get; set; }
    [Required, MaxLength(100)] public string City { get; set; } = "";
    [Required, MaxLength(200)] public string Address { get; set; } = "";
    [MaxLength(20)] public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
    public bool AllowPickup { get; set; } = true;
    public bool AllowDelivery { get; set; } = true;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public TimeOnly? OpeningTime { get; set; }
    public TimeOnly? ClosingTime { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
