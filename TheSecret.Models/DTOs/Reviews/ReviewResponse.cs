
namespace TheSecret.Models.DTOs.Reviews;

public sealed class ReviewResponse
{
    public int Id { get; init; }
    public int ProductId { get; init; }
    public string? ProductName { get; init; }
    public string ReviewerName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTime? UpdatedAt { get; init; }
    public int Rating { get; init; }
    public string Comment { get; init; } = "";
    public bool IsVerifiedPurchase { get; init; }
    public List<string> Images { get; init; } = [];
    public DateTime CreatedAt { get; init; }
}
