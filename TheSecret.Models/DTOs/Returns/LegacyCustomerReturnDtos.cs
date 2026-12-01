using System.ComponentModel.DataAnnotations;
namespace TheSecret.Models.DTOs.Returns;
public sealed class CreateCustomerReturnRequest
{
    [Range(1, int.MaxValue)] public int OrderId { get; init; }
    [Required, MinLength(10), MaxLength(2000)] public string Reason { get; init; } = "";
}
public sealed record CustomerReturnResponse(int Id, int OrderId, string Reason, string Status, DateTime CreatedAt);
