namespace TaskManagement.Domain.MyCalendar;

/// <summary>
/// The dates of an entry. Each is counted from the first one, so a repeat on the 31st falls on the last day of a shorter month and is
/// back on the 31st after it.
/// </summary>
public static class Recurrence
{
    /// <summary>Its dates from <paramref name="from"/> to <paramref name="to"/>, both included, in order.</summary>
    public static IEnumerable<DateOnly> Between(CalendarEntry entry, DateOnly from, DateOnly to)
    {
        var end = End(entry, to);
        for (var n = IndexFrom(entry, from); ; n++)
        {
            var date = At(entry, n);
            if (date > end) yield break;
            if (date >= from) yield return date;
            if (entry.Repeat == RepeatRule.None) yield break;
        }
    }

    /// <summary>Its latest date up to <paramref name="day"/> that is not skipped, or null when there is none.</summary>
    public static DateOnly? LastUpTo(CalendarEntry entry, DateOnly day, IReadOnlySet<DateOnly> skipped)
    {
        var end = End(entry, day);
        var n = entry.Repeat == RepeatRule.None ? 0 : IndexFrom(entry, end);
        for (; n >= 0; n--)
        {
            var date = At(entry, n);
            if (date <= end && !skipped.Contains(date)) return date;
        }
        return null;
    }

    private static DateOnly End(CalendarEntry entry, DateOnly day) => entry.Until is { } until && until < day ? until : day;

    private static DateOnly At(CalendarEntry entry, int n) => entry.Repeat switch
    {
        RepeatRule.Daily => entry.Date.AddDays(n),
        RepeatRule.Weekly => entry.Date.AddDays(7 * n),
        RepeatRule.Monthly => entry.Date.AddMonths(n),
        RepeatRule.Yearly => entry.Date.AddYears(n),
        _ => entry.Date,
    };

    /// <summary>The number of the date in the same day, week, month or year as <paramref name="day"/>: everything numbered lower is before that day.</summary>
    private static int IndexFrom(CalendarEntry entry, DateOnly day)
    {
        if (day <= entry.Date || entry.Repeat == RepeatRule.None) return 0;
        var days = day.DayNumber - entry.Date.DayNumber;
        return entry.Repeat switch
        {
            RepeatRule.Daily => days,
            RepeatRule.Weekly => days / 7,
            RepeatRule.Monthly => (day.Year - entry.Date.Year) * 12 + day.Month - entry.Date.Month,
            _ => day.Year - entry.Date.Year,
        };
    }
}
