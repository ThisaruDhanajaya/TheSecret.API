using System.ComponentModel.DataAnnotations;
namespace TheSecret.Models.Entities;
public class CakeDesign
{
    public int Id { get; set; }
    [MaxLength(150)] public string Name { get; set; } = "";
    [MaxLength(100)] public string CakeType { get; set; } = "Birthday";
    [MaxLength(100)] public string Size { get; set; } = "1 kg";
    [MaxLength(100)] public string Flavor { get; set; } = "Chocolate";
    [MaxLength(2000)] public string? Description { get; set; }
    [MaxLength(500)] public string? ImageUrl { get; set; }
    public decimal StartingPrice { get; set; }
    public bool IsActive { get; set; } = true;
}
