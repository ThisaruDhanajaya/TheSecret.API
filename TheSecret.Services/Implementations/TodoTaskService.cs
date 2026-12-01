
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Tasks;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class TodoTaskService : ITodoTaskService
{
    private readonly ApplicationDbContext _db;

    private static readonly string[] Statuses =
    {
        "New", "Pending", "InProgress",
        "Completed", "Cancelled"
    };

    private static readonly string[] Priorities =
    {
        "Low", "Medium", "High", "Urgent"
    };

    public TodoTaskService(ApplicationDbContext db)
    {
        _db = db;
    }

    private static TodoTaskResponse Map(TodoTask task)
    {
        return new TodoTaskResponse
        {
            Id = task.Id,
            Title = task.Title,
            Description = task.Description,
            Status = task.Status,
            Priority = task.Priority,
            StartAt = task.StartAt,
            DueAt = task.DueAt,
            CompletedAt = task.CompletedAt,
            AssignedToUserId = task.AssignedToUserId,
            OrderId = task.OrderId,
            DeliveryId = task.DeliveryId,
            VendorId = task.VendorId,
            BranchId = task.BranchId,
            CreatedByUserId = task.CreatedByUserId,
            CreatedAt = task.CreatedAt,
            IsOverdue = task.DueAt < DateTime.UtcNow
                && task.Status != "Completed"
                && task.Status != "Cancelled"
        };
    }

    private static DateTime? RequireUtc(DateTime? value)
    {
        if (value.HasValue &&
            value.Value.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Dates must be UTC, e.g. 2026-11-18T09:00:00Z.");
        }

        return value;
    }

    private async Task ValidateAsync(
        SaveTodoTaskRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.Title))
            throw new ArgumentException("Task title is required.");

        if (!Statuses.Contains(r.Status))
            throw new ArgumentException("Invalid task status.");

        if (!Priorities.Contains(r.Priority))
            throw new ArgumentException("Invalid task priority.");

        RequireUtc(r.StartAt);
        RequireUtc(r.DueAt);

        if (r.StartAt.HasValue && r.DueAt.HasValue &&
            r.DueAt <= r.StartAt)
        {
            throw new ArgumentException(
                "Due date must be after start date.");
        }

        if (r.AssignedToUserId is int userId &&
            !await _db.Users.AnyAsync(x => x.Id == userId && x.IsActive &&
                (x.Role == "Admin" || x.Role == "Staff" || x.Role == "BranchManager")))
        {
            throw new ArgumentException("Choose an active team member as the assignee.");
        }

        if (r.OrderId is int orderId &&
            !await _db.Orders.AnyAsync(x => x.Id == orderId))
        {
            throw new ArgumentException("Order not found.");
        }

        if (r.DeliveryId is int deliveryId &&
            !await _db.Deliveries.AnyAsync(x =>
                x.Id == deliveryId &&
                (r.OrderId == null ||
                 x.OrderId == r.OrderId)))
        {
            throw new ArgumentException(
                "Delivery not found or does not match order.");
        }

        if (r.VendorId is int vendorId &&
            !await _db.Vendors.AnyAsync(x =>
                x.Id == vendorId && x.IsActive))
        {
            throw new ArgumentException("Active vendor not found.");
        }

        if (r.BranchId is int branchId &&
            !await _db.Branches.AnyAsync(x =>
                x.Id == branchId))
        {
            throw new ArgumentException("Branch not found.");
        }
    }

    public async Task<TodoTaskPageResponse> GetAllAsync(
        int page, int pageSize, string? search,
        string? status, string? priority,
        int? assignedToUserId)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Set<TodoTask>()
            .AsNoTracking()
            .Where(x => !x.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.Title.Contains(term) ||
                (x.Description != null &&
                 x.Description.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);

        if (!string.IsNullOrWhiteSpace(priority))
            query = query.Where(x => x.Priority == priority);

        if (assignedToUserId.HasValue)
            query = query.Where(x =>
                x.AssignedToUserId == assignedToUserId);

        var total = await query.CountAsync();

        var tasks = await query
            .OrderBy(x => x.DueAt == null)
            .ThenBy(x => x.DueAt)
            .ThenByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new TodoTaskPageResponse
        {
            Total = total,
            Page = page,
            PageSize = pageSize,
            Items = tasks.Select(Map).ToList()
        };
    }

    public async Task<TodoTaskResponse?> GetByIdAsync(int id)
    {
        var task = await _db.Set<TodoTask>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.Id == id && !x.IsDeleted);

        return task is null ? null : Map(task);
    }

    public async Task<TodoTaskStatsResponse> GetStatsAsync()
    {
        var now = DateTime.UtcNow;

        var query = _db.Set<TodoTask>()
            .AsNoTracking()
            .Where(x => !x.IsDeleted);

        return new TodoTaskStatsResponse
        {
            Total = await query.CountAsync(),
            New = await query.CountAsync(
                x => x.Status == "New"),
            Pending = await query.CountAsync(
                x => x.Status == "Pending"),
            InProgress = await query.CountAsync(
                x => x.Status == "InProgress"),
            Completed = await query.CountAsync(
                x => x.Status == "Completed"),
            Overdue = await query.CountAsync(x =>
                x.DueAt < now &&
                x.Status != "Completed" &&
                x.Status != "Cancelled")
        };
    }

    public async Task<TodoTaskResponse> CreateAsync(
        SaveTodoTaskRequest request, int adminId)
    {
        await ValidateAsync(request);

        var task = new TodoTask
        {
            Title = request.Title.Trim(),
            Description = request.Description,
            Status = request.Status,
            Priority = request.Priority,
            StartAt = request.StartAt,
            DueAt = request.DueAt,
            AssignedToUserId = request.AssignedToUserId,
            OrderId = request.OrderId,
            DeliveryId = request.DeliveryId,
            VendorId = request.VendorId,
            BranchId = request.BranchId,
            CreatedByUserId = adminId,
            CompletedAt = request.Status == "Completed"
                ? DateTime.UtcNow : null
        };

        _db.Set<TodoTask>().Add(task);
        await _db.SaveChangesAsync();

        return Map(task);
    }

    public async Task<bool> UpdateAsync(
        int id, SaveTodoTaskRequest request)
    {
        await ValidateAsync(request);

        var task = await _db.Set<TodoTask>()
            .FirstOrDefaultAsync(x =>
                x.Id == id && !x.IsDeleted);

        if (task is null) return false;

        task.Title = request.Title.Trim();
        task.Description = request.Description;
        task.Status = request.Status;
        task.Priority = request.Priority;
        task.StartAt = request.StartAt;
        task.DueAt = request.DueAt;
        task.AssignedToUserId = request.AssignedToUserId;
        task.OrderId = request.OrderId;
        task.DeliveryId = request.DeliveryId;
        task.VendorId = request.VendorId;
        task.BranchId = request.BranchId;
        task.CompletedAt = request.Status == "Completed"
            ? task.CompletedAt ?? DateTime.UtcNow
            : null;
        task.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ChangeStatusAsync(
        int id, string status)
    {
        if (!Statuses.Contains(status))
            throw new ArgumentException("Invalid task status.");

        var task = await _db.Set<TodoTask>()
            .FirstOrDefaultAsync(x =>
                x.Id == id && !x.IsDeleted);

        if (task is null) return false;

        task.Status = status;
        task.CompletedAt = status == "Completed"
            ? task.CompletedAt ?? DateTime.UtcNow
            : null;
        task.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var task = await _db.Set<TodoTask>()
            .FirstOrDefaultAsync(x =>
                x.Id == id && !x.IsDeleted);

        if (task is null) return false;

        task.IsDeleted = true;
        task.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return true;
    }
}
