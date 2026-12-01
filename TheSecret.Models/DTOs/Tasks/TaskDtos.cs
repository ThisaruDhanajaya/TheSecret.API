
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Tasks;

public sealed class SaveTodoTaskRequest
{
    [Required, MaxLength(200)]
    public string Title { get; set; } = "";

    [MaxLength(3000)]
    public string? Description { get; set; }

    [Required]
    public string Status { get; set; } = "New";

    [Required]
    public string Priority { get; set; } = "Medium";

    public DateTime? StartAt { get; set; }
    public DateTime? DueAt { get; set; }

    public int? AssignedToUserId { get; set; }

    public int? OrderId { get; set; }
    public int? DeliveryId { get; set; }
    public int? VendorId { get; set; }
    public int? BranchId { get; set; }
}

public sealed class ChangeTaskStatusRequest
{
    [Required]
    public string Status { get; set; } = "";
}

public sealed class TodoTaskResponse
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string Status { get; set; } = "";
    public string Priority { get; set; } = "";

    public DateTime? StartAt { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public int? AssignedToUserId { get; set; }
    public int? OrderId { get; set; }
    public int? DeliveryId { get; set; }
    public int? VendorId { get; set; }
    public int? BranchId { get; set; }

    public int CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsOverdue { get; set; }
}

public sealed class TodoTaskStatsResponse
{
    public int Total { get; set; }
    public int New { get; set; }
    public int Pending { get; set; }
    public int InProgress { get; set; }
    public int Completed { get; set; }
    public int Overdue { get; set; }
}

public sealed class TodoTaskPageResponse
{
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<TodoTaskResponse> Items { get; set; } = new();
}
