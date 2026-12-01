using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Analytics;

public sealed class AnalyticsQuery : IValidatableObject
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }

    private (DateOnly Start, DateOnly End) GetDates()
    {
        var end = To ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var start = From ?? DateOnly.FromDayNumber(Math.Max(0, end.DayNumber - 29));
        return (start, end);
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var (start, end) = GetDates();
        if (start > end)
        {
            yield return new("From must be on or before To.", [nameof(From), nameof(To)]);
        }
        else if (end.DayNumber - start.DayNumber >= 366)
        {
            yield return new("The date range must contain at most 366 days.", [nameof(From), nameof(To)]);
        }

        if (end == DateOnly.MaxValue)
        {
            yield return new("To must be before 9999-12-31.", [nameof(To)]);
        }
    }

    public (DateTime StartUtc, DateTime EndUtcExclusive) GetDateRangeUtc()
    {
        var error = Validate(new ValidationContext(this)).FirstOrDefault();
        if (error is not null)
        {
            throw new ArgumentException(error.ErrorMessage);
        }

        var (start, end) = GetDates();
        return (start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            end.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
    }
}
