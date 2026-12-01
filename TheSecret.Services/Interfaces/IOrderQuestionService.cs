
using TheSecret.Models.DTOs.Support;

namespace TheSecret.Services.Interfaces;

public interface IOrderQuestionService
{
    Task<OrderQuestionResponse> CreateAsync(
        int orderId,
        int customerId,
        CreateOrderQuestionRequest request);

    Task<List<OrderQuestionResponse>> GetForOrderAsync(
        int orderId,
        int userId,
        string role);

    Task<List<OrderQuestionResponse>> GetInboxAsync(
        int userId,
        string role);

    Task<OrderQuestionResponse> ReplyAsync(
        int questionId,
        int userId,
        string role,
        CreateQuestionReplyRequest request);

    Task AssignVendorAsync(
        int questionId,
        int vendorId);

    Task UpdateStatusAsync(
        int questionId,
        string status);
}
