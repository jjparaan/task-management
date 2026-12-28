using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Application.Teams;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.Settings;

namespace TaskManagement.Application.Calendar;

/// <summary>What the calendar use cases share.</summary>
internal static class CalendarRules
{
    public const string LostRace = "Someone else changed this schedule at the same moment. Try again.";

    /// <summary>The last day that can be planned: the end of the month <c>scheduler_max_months_ahead</c> months from now.</summary>
    public static DateOnly LastDay(DateOnly today, ISystemSettings settings) =>
        new DateOnly(today.Year, today.Month, 1).AddMonths(settings.GetInt(SettingNames.MaxMonthsAhead) + 1).AddDays(-1);

    public static string TooFar(DateOnly lastDay) => $"Choose a date up to {AuditText.Day(lastDay)}.";

    /// <summary>Reads a month; false (with an error on <c>month</c>) unless it is a real one in a sensible year.</summary>
    public static bool TryMonth(string? text, ValidationErrors errors, out DateOnly first)
    {
        if (PhilippineTime.TryParseMonth(text, out first) && first.Year is >= UsualHolidays.MinYear and <= UsualHolidays.MaxYear) return true;
        errors.Add("month", "Choose a month.");
        return false;
    }

    /// <summary>Names by user id for every account, active or not.</summary>
    public static Dictionary<string, string> Names(IEnumerable<UserAccount> accounts) =>
        accounts.ToDictionary(a => a.Id, TeamRules.DisplayName);

    public static string NameOf(this IReadOnlyDictionary<string, string> names, string userId) => names.GetValueOrDefault(userId, "Unknown person");

    /// <summary>The names in one line, by name, for the audit log; null when there is nobody.</summary>
    public static string? Line(this IReadOnlyDictionary<string, string> names, IEnumerable<string> userIds)
    {
        var line = string.Join(", ", userIds.Select(names.NameOf).Order(StringComparer.OrdinalIgnoreCase));
        return line.Length == 0 ? null : line;
    }

    public static string By(CurrentUser caller) => caller.Name ?? caller.Username ?? "";
}
