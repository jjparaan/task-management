namespace TaskManagement.Domain.Calendar;

/// <summary>
/// The Philippine holidays whose dates can be worked out for any year. Those announced year by year (Eid'l Fitr, Eid'l Adha, Chinese
/// New Year and one-off declarations) are not here: they are added by hand.
/// </summary>
public static class UsualHolidays
{
    public const int MinYear = 2000;
    public const int MaxYear = 2100;

    public static IReadOnlyList<(DateOnly Date, string Name)> For(int year)
    {
        var easter = Easter(year);
        return new (DateOnly Date, string Name)[]
        {
            (new(year, 1, 1), "New Year's Day"),
            (easter.AddDays(-3), "Maundy Thursday"),
            (easter.AddDays(-2), "Good Friday"),
            (new(year, 4, 9), "Araw ng Kagitingan"),
            (new(year, 5, 1), "Labor Day"),
            (new(year, 6, 12), "Independence Day"),
            (new(year, 8, 21), "Ninoy Aquino Day"),
            (LastMondayOfAugust(year), "National Heroes Day"),
            (new(year, 11, 1), "All Saints' Day"),
            (new(year, 11, 30), "Bonifacio Day"),
            (new(year, 12, 8), "Immaculate Conception"),
            (new(year, 12, 25), "Christmas Day"),
            (new(year, 12, 30), "Rizal Day"),
            (new(year, 12, 31), "Last day of the year"),
        }
        .GroupBy(h => h.Date) // Holy Week can fall on April 9, as in 2020: one entry with both names
        .Select(g => (g.Key, string.Join(" and ", g.Select(h => h.Name))))
        .OrderBy(h => h.Key).ToList();
    }

    private static DateOnly LastMondayOfAugust(int year)
    {
        var day = new DateOnly(year, 8, 31);
        while (day.DayOfWeek != DayOfWeek.Monday) day = day.AddDays(-1);
        return day;
    }

    /// <summary>Easter Sunday, by the anonymous Gregorian algorithm.</summary>
    private static DateOnly Easter(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100;
        int d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
        int h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4;
        int l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451;
        var n = h + l - 7 * m + 114;
        return new DateOnly(year, n / 31, n % 31 + 1);
    }
}
