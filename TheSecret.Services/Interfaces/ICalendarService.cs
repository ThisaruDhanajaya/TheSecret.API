
using TheSecret.Models.DTOs.Calendar;

namespace TheSecret.Services.Interfaces;

public interface ICalendarService
{
    Task<List<CalendarEventResponse>> GetAllAsync(
        DateTime start,
        DateTime end,
        string? search,
        string? category);

    Task<CalendarEventResponse?> GetByIdAsync(int id);

    Task<CalendarEventResponse> CreateAsync(
        CalendarEventRequest request,
        int adminUserId);

    Task<bool> UpdateAsync(
        int id,
        CalendarEventRequest request);

    Task<bool> DeleteAsync(int id);
}
