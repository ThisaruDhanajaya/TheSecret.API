using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.Entities;

public sealed class CustomerReturnRequest
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int OrderId { get; set; }
    [Required, MaxLength(2000)] public string Reason { get; set; } = "";
    [Required, MaxLength(30)] public string Status { get; set; } = "Submitted";
    public DateTime CreatedAt { get; set; }
}
