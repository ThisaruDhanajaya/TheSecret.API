namespace TheSecret.Models.DTOs.Users;

public sealed record AdminCustomerResponse(
    int Id, string FullName, string Email, string? PhoneNumber,
    bool IsActive, DateTime CreatedAt, int OrderCount, decimal TotalSpent, string Currency);
