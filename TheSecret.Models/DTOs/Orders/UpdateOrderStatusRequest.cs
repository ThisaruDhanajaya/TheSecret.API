
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Orders;

public sealed class UpdateOrderStatusRequest
{
    [Required]
    public string Status { get; init; } = "";
}
