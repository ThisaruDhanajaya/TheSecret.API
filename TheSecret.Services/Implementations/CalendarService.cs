
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Calendar;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class CalendarService : ICalendarService
{
    private readonly ApplicationDbContext _db;

    private static readonly string[] Categories =
    {
        "General",
        "Order",
        "Delivery",
        "Vendor",
        "Meeting",
        "Marketing",
        "Holiday"
    };

    private static readonly string[] Statuses =
    {
        "Scheduled",
        "InProgress",
        "Completed",
        "Cancelled"
    };

    public CalendarService(ApplicationDbContext db)
    {
        _db = db;
    }

    private static CalendarEventResponse Map(CalendarEvent e)
    {
        return new CalendarEventResponse
        {
            Id = e.Id,
            Title = e.Title,
            Description = e.Description,
            StartAt = e.StartAt,
            EndAt = e.EndAt,
            IsAllDay = e.IsAllDay,
            Category = e.Category,
            Status = e.Status,
            Color = e.Color,
            OrderId = e.OrderId,
            VendorId = e.VendorId,
            BranchId = e.BranchId,
            CreatedByUserId = e.CreatedByUserId,
            CreatedAt = e.CreatedAt,
            UpdatedAt = e.UpdatedAt
        };
    }

    private static void ValidateDates(DateTime start, DateTime end)
    {
        if (start.Kind != DateTimeKind.Utc ||
            end.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Dates must be UTC timestamps ending in Z.");
        }

        if (start >= end)
            throw new ArgumentException(
                "End date must be after start date.");
    }

    private async Task ValidateRequestAsync(
        CalendarEventRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title) ||
            request.Title.Length > 200 || request.Description?.Length > 2000)
        {
            throw new ArgumentException("Invalid event title.");
        }

        ValidateDates(request.StartAt, request.EndAt);

        if (!Categories.Contains(request.Category))
            throw new ArgumentException("Invalid category.");

        if (!Statuses.Contains(request.Status))
            throw new ArgumentException("Invalid status.");

        if (request.Color is null || !Regex.IsMatch(
            request.Color,
            "^#[0-9a-fA-F]{6}$"))
        {
            throw new ArgumentException("Invalid color.");
        }

        if (request.OrderId.HasValue &&
            !await _db.Orders.AnyAsync(
                o => o.Id == request.OrderId.Value))
        {
            throw new ArgumentException("Order not found.");
        }

        if (request.BranchId.HasValue &&
            !await _db.Branches.AnyAsync(
                b => b.Id == request.BranchId.Value))
        {
            throw new ArgumentException("Branch not found.");
        }

        if (request.VendorId.HasValue &&
            !await _db.Vendors.AnyAsync(
                v => v.Id == request.VendorId.Value))
        {
            throw new ArgumentException("Vendor not found.");
        }
    }

    public async Task<List<CalendarEventResponse>> GetAllAsync(
        DateTime start,
        DateTime end,
        string? search,
        string? category)
    {
        ValidateDates(start, end);

        if (end - start > TimeSpan.FromDays(366))
        {
            throw new ArgumentException(
                "Maximum calendar range is 366 days.");
        }

        var query = _db.Set<CalendarEvent>()
            .AsNoTracking()
            .Where(e => e.StartAt < end && e.EndAt > start);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e => e.Title.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            if (!Categories.Contains(category))
                throw new ArgumentException("Invalid category.");

            query = query.Where(e => e.Category == category);
        }

        var events = await query
            .OrderBy(e => e.StartAt)
            .ThenBy(e => e.Id)
            .Take(2000)
            .ToListAsync();

        return events.Select(Map).ToList();
    }

    public async Task<CalendarEventResponse?> GetByIdAsync(int id)
    {
        var entity = await _db.Set<CalendarEvent>()
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id);

        return entity == null ? null : Map(entity);
    }

    public async Task<CalendarEventResponse> CreateAsync(
        CalendarEventRequest request,
        int adminUserId)
    {
        await ValidateRequestAsync(request);

        var entity = new CalendarEvent
        {
            Title = request.Title.Trim(),
            Description = request.Description,
            StartAt = request.StartAt,
            EndAt = request.EndAt,
            IsAllDay = request.IsAllDay,
            Category = request.Category,
            Status = request.Status,
            Color = request.Color,
            OrderId = request.OrderId,
            VendorId = request.VendorId,
            BranchId = request.BranchId,
            CreatedByUserId = adminUserId
        };

        _db.Set<CalendarEvent>().Add(entity);
        await _db.SaveChangesAsync();

        return Map(entity);
    }

    public async Task<bool> UpdateAsync(
        int id, CalendarEventRequest request)
    {
        await ValidateRequestAsync(request);

        var entity = await _db.Set<CalendarEvent>()
            .FirstOrDefaultAsync(e => e.Id == id);

        if (entity == null)
            return false;

        entity.Title = request.Title.Trim();
        entity.Description = request.Description;
        entity.StartAt = request.StartAt;
        entity.EndAt = request.EndAt;
        entity.IsAllDay = request.IsAllDay;
        entity.Category = request.Category;
        entity.Status = request.Status;
        entity.Color = request.Color;
        entity.OrderId = request.OrderId;
        entity.VendorId = request.VendorId;
        entity.BranchId = request.BranchId;
        entity.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var entity = await _db.Set<CalendarEvent>()
            .FirstOrDefaultAsync(e => e.Id == id);

        if (entity == null)
            return false;

        _db.Set<CalendarEvent>().Remove(entity);
        await _db.SaveChangesAsync();

        return true;
    }
}
