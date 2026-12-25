using System.Globalization;

namespace TaskManagement.Application.Common;

/// <summary>
/// Every date in the app is a Philippine calendar day. The country has no daylight saving, so a fixed UTC+08:00 offset is
/// exact; this is the only place the offset is written.
/// </summary>
public static class PhilippineTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(8);

    /// <summary>The Philippine calendar date of an instant (23:00 UTC on Sunday is already Monday here).</summary>
    public static DateOnly DateOf(DateTimeOffset instant) => DateOnly.FromDateTime(instant.ToOffset(Offset).DateTime);

    public static DateOnly Today(TimeProvider clock) => DateOf(clock.GetUtcNow());

    /// <summary>Reads a real date written <c>yyyy-MM-dd</c>.</summary>
    public static bool TryParseDay(string? text, out DateOnly day) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    /// <summary>Reads a month written <c>yyyy-MM</c> as its first day.</summary>
    public static bool TryParseMonth(string? text, out DateOnly firstDay) =>
        DateOnly.TryParseExact(text, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out firstDay);

    public static string MonthText(DateOnly day) => day.ToString("yyyy-MM", CultureInfo.InvariantCulture);
}
