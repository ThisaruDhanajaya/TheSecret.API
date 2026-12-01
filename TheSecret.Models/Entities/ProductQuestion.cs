using System.ComponentModel.DataAnnotations;
namespace TheSecret.Models.Entities;
public sealed class ProductQuestion
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int CustomerId { get; set; }
    public User Customer { get; set; } = null!;
    [Required, MaxLength(1000)] public string Question { get; set; } = "";
    [MaxLength(4000)] public string? Answer { get; set; }
    public bool IsPublished { get; set; }
    public int? AnsweredById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? AnsweredAt { get; set; }
}
