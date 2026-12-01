namespace TheSecret.Models.DTOs.Reviews;

public sealed record PublicReviewResponse(int Id, string ReviewerName, int Rating, string Comment, DateTime CreatedAt);
