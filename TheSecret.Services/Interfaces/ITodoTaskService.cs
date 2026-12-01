
using TheSecret.Models.DTOs.Tasks;

namespace TheSecret.Services.Interfaces;

public interface ITodoTaskService
{
    Task<TodoTaskPageResponse> GetAllAsync(
        int page, int pageSize, string? search,
        string? status, string? priority,
        int? assignedToUserId);

    Task<TodoTaskResponse?> GetByIdAsync(int id);

    Task<TodoTaskStatsResponse> GetStatsAsync();

    Task<TodoTaskResponse> CreateAsync(
        SaveTodoTaskRequest request, int adminId);

    Task<bool> UpdateAsync(
        int id, SaveTodoTaskRequest request);

    Task<bool> ChangeStatusAsync(
        int id, string status);

    Task<bool> DeleteAsync(int id);
}
