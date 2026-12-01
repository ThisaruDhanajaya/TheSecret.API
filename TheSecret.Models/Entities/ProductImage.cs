using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace TheSecret.Models.Entities;

public class ProductImage
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    [JsonIgnore]
    public Product Product { get; set; } = null!;

    [Required, MaxLength(500)]
    public string ImageUrl { get; set; } = "";

    public bool IsPrimary { get; set; }

    public int SortOrder { get; set; }

    [JsonIgnore]
    public byte[]? Data { get; set; }

    [MaxLength(100)]
    public string? ContentType { get; set; }
}