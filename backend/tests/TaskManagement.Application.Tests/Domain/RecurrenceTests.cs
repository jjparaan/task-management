using TaskManagement.Domain.MyCalendar;

namespace TaskManagement.Application.Tests.Domain;

public class RecurrenceTests
{
    private static DateOnly D(string day) => DateOnly.Parse(day);
    private static string Text(IEnumerable<DateOnly> days) => string.Join(",", days.Select(d => d.ToString("yyyy-MM-dd")));

    [Theory]
    [InlineData(RepeatRule.None, "2027-01-15", null, "2027-01-01", "2027-01-31", "2027-01-15")]
    [InlineData(RepeatRule.None, "2027-01-15", null, "2027-02-01", "2027-02-28", "")]
    [InlineData(RepeatRule.Daily, "2027-01-30", null, "2027-01-01", "2027-01-31", "2027-01-30,2027-01-31")]
    [InlineData(RepeatRule.Daily, "2026-01-30", "2027-01-02", "2027-01-01", "2027-01-31", "2027-01-01,2027-01-02")]
    [InlineData(RepeatRule.Weekly, "2026-12-25", null, "2027-01-01", "2027-01-31", "2027-01-01,2027-01-08,2027-01-15,2027-01-22,2027-01-29")]
    [InlineData(RepeatRule.Weekly, "2026-12-25", "2027-01-14", "2027-01-02", "2027-01-31", "2027-01-08")]
    [InlineData(RepeatRule.Monthly, "2027-01-31", null, "2027-02-01", "2027-03-31", "2027-02-28,2027-03-31")]
    [InlineData(RepeatRule.Monthly, "2027-01-05", null, "2027-02-06", "2027-03-31", "2027-03-05")]
    [InlineData(RepeatRule.Yearly, "2024-02-29", null, "2027-01-01", "2028-12-31", "2027-02-28,2028-02-29")]
    [InlineData(RepeatRule.Yearly, "2027-05-01", null, "2026-01-01", "2026-12-31", "")]
    public void Dates_are_counted_from_the_first_one(RepeatRule repeat, string first, string? until, string from, string to, string expected)
    {
        var entry = new CalendarEntry { Date = D(first), Repeat = repeat, Until = until is null ? null : D(until) };

        Assert.Equal(expected, Text(Recurrence.Between(entry, D(from), D(to))));
    }

    [Theory]
    [InlineData(RepeatRule.None, null, "2027-01-04", "", null)]
    [InlineData(RepeatRule.None, null, "2027-03-04", "", "2027-01-05")]
    [InlineData(RepeatRule.None, null, "2027-03-04", "2027-01-05", null)]
    [InlineData(RepeatRule.Weekly, null, "2027-01-18", "", "2027-01-12")]
    [InlineData(RepeatRule.Weekly, null, "2027-01-19", "", "2027-01-19")]
    [InlineData(RepeatRule.Weekly, null, "2027-01-19", "2027-01-19", "2027-01-12")]
    [InlineData(RepeatRule.Weekly, "2027-01-13", "2027-06-01", "", "2027-01-12")]
    [InlineData(RepeatRule.Monthly, null, "2027-03-04", "", "2027-02-05")]
    [InlineData(RepeatRule.Yearly, null, "2028-01-04", "", "2027-01-05")]
    public void The_latest_date_leaves_out_later_and_skipped_ones(RepeatRule repeat, string? until, string day, string skipped, string? expected)
    {
        var entry = new CalendarEntry { Date = D("2027-01-05"), Repeat = repeat, Until = until is null ? null : D(until) };
        var skips = skipped.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(D).ToHashSet();

        Assert.Equal(expected, Recurrence.LastUpTo(entry, D(day), skips)?.ToString("yyyy-MM-dd"));
    }
}
