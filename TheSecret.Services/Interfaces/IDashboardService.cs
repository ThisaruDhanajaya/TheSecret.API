
using TheSecret.Models.DTOs.Dashboard;

namespace TheSecret.Services.Interfaces;

public interface IDashboardService
{
    Task<DashboardSummaryResponse> GetSummaryAsync(
        CancellationToken cancellationToken = default);
}
