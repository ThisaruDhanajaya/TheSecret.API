
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Support;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class OrderQuestionService : IOrderQuestionService
{
    private readonly ApplicationDbContext _db;
    private readonly IPermissionService _permissions;

    public OrderQuestionService(ApplicationDbContext db, IPermissionService permissions)
    {
        _db = db;
        _permissions = permissions;
    }

    private async Task CheckAdminAsync(string role)
    {
        if (role == "Admin" && !await _permissions.HasPermissionAsync(role, "support.edit")) throw new ApiException(403, "Question management permission is required.");
    }
    private IQueryable<OrderQuestion> Accessible(
        int userId, string role)
    {
        var query = _db.OrderQuestions.AsNoTracking();

        if (role == "Admin")
            return query;

        if (role == "Vendor")
        {
            return query.Where(q =>
                q.AssignedVendorId != null &&
                _db.VendorUserAccesses.Any(a =>
                    a.UserId == userId &&
                    a.IsActive && a.Vendor.IsActive &&
                    a.VendorId == q.AssignedVendorId));
        }

        if (role == "Customer")
            return query.Where(q => q.CustomerId == userId);

        return query.Where(q => false);
    }

    private static IQueryable<OrderQuestion> WithReplies(
        IQueryable<OrderQuestion> query, string role)
    {
        return query
            .Include(q => q.Replies
                .Where(r => role == "Admin" ||
                    (role == "Vendor"
                        ? r.IsInternal
                        : !r.IsInternal)));
    }

    private static OrderQuestionResponse Map(
        OrderQuestion q)
    {
        return new OrderQuestionResponse
        {
            Id = q.Id,
            OrderId = q.OrderId,
            OrderItemId = q.OrderItemId,
            CustomerId = q.CustomerId,
            Question = q.Question,
            Status = q.Status,
            AssignedVendorId = q.AssignedVendorId,
            CreatedAt = q.CreatedAt,
            Replies = q.Replies
                .OrderBy(r => r.CreatedAt)
                .ThenBy(r => r.Id)
                .Select(r => new QuestionReplyResponse
                {
                    Id = r.Id,
                    SenderId = r.SenderId,
                    SenderRole = r.SenderRole,
                    Message = r.Message,
                    IsInternal = r.IsInternal,
                    CreatedAt = r.CreatedAt
                })
                .ToList()
        };
    }

    public async Task<OrderQuestionResponse> CreateAsync(
        int orderId,
        int customerId,
        CreateOrderQuestionRequest request)
    {
        var ownsOrder = await _db.Orders.AnyAsync(o =>
            o.Id == orderId &&
            o.UserId == customerId);

        if (!ownsOrder)
            throw new UnauthorizedAccessException();

        if (request.OrderItemId is int itemId)
        {
            var validItem = await _db.OrderItems.AnyAsync(i =>
                i.Id == itemId &&
                i.OrderId == orderId);

            if (!validItem)
                throw new ArgumentException(
                    "Order item does not belong to this order.");
        }

        if (string.IsNullOrWhiteSpace(request.Question) || request.Question.Length > 2000)
            throw new ArgumentException("Question is required.");

        var entity = new OrderQuestion
        {
            OrderId = orderId,
            OrderItemId = request.OrderItemId,
            CustomerId = customerId,
            Question = request.Question.Trim(),
            Status = "Open"
        };

        _db.OrderQuestions.Add(entity);
        await _db.SaveChangesAsync();

        return Map(entity);
    }

    public async Task<List<OrderQuestionResponse>> GetForOrderAsync(
        int orderId, int userId, string role)
    {
        await CheckAdminAsync(role);
        if (role == "Customer" &&
            !await _db.Orders.AnyAsync(o =>
                o.Id == orderId && o.UserId == userId))
        {
            throw new UnauthorizedAccessException();
        }

        var questions = await WithReplies(
                Accessible(userId, role)
                    .Where(q => q.OrderId == orderId), role)
            .AsSplitQuery()
            .OrderByDescending(q => q.CreatedAt)
            .Take(100)
            .ToListAsync();

        return questions.Select(Map).ToList();
    }

    public async Task<List<OrderQuestionResponse>> GetInboxAsync(
        int userId, string role)
    {
        await CheckAdminAsync(role);
        if (role != "Admin" && role != "Vendor")
            throw new UnauthorizedAccessException();

        var questions = await WithReplies(
                Accessible(userId, role), role)
            .AsSplitQuery()
            .OrderByDescending(q => q.CreatedAt)
            .Take(100)
            .ToListAsync();

        return questions.Select(Map).ToList();
    }

    public async Task<OrderQuestionResponse> ReplyAsync(
        int questionId,
        int userId,
        string role,
        CreateQuestionReplyRequest request)
    {
        await CheckAdminAsync(role);
        var permitted = await Accessible(userId, role)
            .AnyAsync(q => q.Id == questionId);

        if (!permitted)
            throw new UnauthorizedAccessException();

        var question = await _db.OrderQuestions
            .FirstAsync(q => q.Id == questionId);

        if (question.Status == "Closed")
            throw new InvalidOperationException(
                "This question is closed.");

        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > 4000)
            throw new ArgumentException("Message is required.");

        var reply = new OrderQuestionReply
        {
            OrderQuestionId = questionId,
            SenderId = userId,
            SenderRole = role,
            Message = request.Message.Trim(),

            // Vendor messages are private to Admin/Vendor.
            IsInternal = role == "Vendor" || (role == "Admin" && request.IsInternal)
        };

        _db.OrderQuestionReplies.Add(reply);

        question.Status = role switch
        {
            "Vendor" => "PendingVendor",
            "Admin" => request.IsInternal ? "PendingVendor" : "Answered",
            _ => "Open"
        };

        await _db.SaveChangesAsync();

        var updated = await WithReplies(
                Accessible(userId, role)
                    .Where(q => q.Id == questionId), role)
            .AsSplitQuery()
            .SingleAsync();

        return Map(updated);
    }

    public async Task AssignVendorAsync(
        int questionId, int vendorId)
    {
        var question = await _db.OrderQuestions
            .FirstOrDefaultAsync(q => q.Id == questionId);

        if (question == null)
            throw new KeyNotFoundException("Question not found.");

        if (question.OrderItemId is null)
            throw new ArgumentException(
                "Select an order item before assigning a vendor.");

        if (question.Status == "Closed")
            throw new InvalidOperationException(
                "Cannot assign a closed question.");

        var vendorExists = await _db.Vendors.AnyAsync(v =>
            v.Id == vendorId && v.IsActive);

        if (!vendorExists)
            throw new ArgumentException("Vendor is not active.");

        var productId = await _db.OrderItems.Where(i => i.Id == question.OrderItemId).Select(i => i.ProductId).SingleAsync();
        if (!await _db.VendorProducts.AnyAsync(v => v.VendorId == vendorId && v.ProductId == productId && v.IsAvailable))
            throw new ArgumentException("Vendor is not assigned to this product.");
        question.AssignedVendorId = vendorId;
        question.Status = "PendingVendor";

        await _db.SaveChangesAsync();
    }

    public async Task UpdateStatusAsync(
        int questionId, string status)
    {
        var valid = new[]
        {
            "Open", "PendingVendor", "Answered", "Closed"
        };

        if (!valid.Contains(status))
            throw new ArgumentException("Invalid status.");

        var question = await _db.OrderQuestions
            .FirstOrDefaultAsync(q => q.Id == questionId);

        if (question == null)
            throw new KeyNotFoundException("Question not found.");

        question.Status = status;

        await _db.SaveChangesAsync();
    }
}
