using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Holidays;

public record HolidayDto(Guid Id, DateOnly Date, string Name);

public record SaveHolidayRequest(string? Date, string? Name);

public record UsualHolidayDto(DateOnly Date, string Name, bool AlreadyListed);

public record AddHolidaysRequest(List<SaveHolidayRequest>? Holidays);

public record AddedHolidaysDto(int Added, int Skipped);

internal static class HolidayRules
{
    public const string DateTaken = "There is already a holiday on this date.";

    /// <summary>The date and the trimmed name; errors go under <paramref name="prefix"/> + <c>date</c> or <c>name</c>.</summary>
    public static (DateOnly Date, string Name) Read(SaveHolidayRequest? request, ValidationErrors errors, string prefix = "")
    {
        if (!PhilippineTime.TryParseDay(request?.Date, out var date)) errors.Add(prefix + "date", "Enter a date.");
        else if (date.Year is < UsualHolidays.MinYear or > UsualHolidays.MaxYear)
            errors.Add(prefix + "date", $"The year must be {UsualHolidays.MinYear} to {UsualHolidays.MaxYear}.");
        var name = request?.Name?.Trim() ?? "";
        if (name.Length == 0) errors.Add(prefix + "name", "Name is required.");
        else if (name.Length > 100) errors.Add(prefix + "name", "Name must be 100 characters or fewer.");
        return (date, name);
    }

    public static bool ValidYear(int year) => year is >= UsualHolidays.MinYear and <= UsualHolidays.MaxYear;
}
