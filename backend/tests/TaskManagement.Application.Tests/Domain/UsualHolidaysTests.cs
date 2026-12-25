using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Tests.Domain;

public class UsualHolidaysTests
{
    private static DateOnly On(int year, string name) => UsualHolidays.For(year).Single(h => h.Name == name).Date;

    [Fact]
    public void A_year_has_fourteen_in_date_order()
    {
        var holidays = UsualHolidays.For(2027);

        Assert.Equal(14, holidays.Count);
        Assert.Equal(holidays.Select(h => h.Date).Order(), holidays.Select(h => h.Date));
        Assert.Equal(new DateOnly(2027, 3, 25), On(2027, "Maundy Thursday"));
        Assert.Equal(new DateOnly(2027, 3, 26), On(2027, "Good Friday"));
        Assert.Equal(new DateOnly(2027, 8, 30), On(2027, "National Heroes Day"));
    }

    [Theory]
    [InlineData(2024, 3, 29)]
    [InlineData(2025, 4, 18)]
    [InlineData(2026, 4, 3)]
    [InlineData(2028, 4, 14)]
    [InlineData(2038, 4, 23)]
    public void Good_friday_moves_with_easter(int year, int month, int day) => Assert.Equal(new DateOnly(year, month, day), On(year, "Good Friday"));

    [Fact]
    public void Two_holidays_on_one_date_become_one_entry()
    {
        var holidays = UsualHolidays.For(2020);

        Assert.Equal(13, holidays.Count);
        Assert.Equal("Maundy Thursday and Araw ng Kagitingan", holidays.Single(h => h.Date == new DateOnly(2020, 4, 9)).Name);
        for (var year = UsualHolidays.MinYear; year <= UsualHolidays.MaxYear; year++)
            Assert.Equal(UsualHolidays.For(year).Count, UsualHolidays.For(year).Select(h => h.Date).Distinct().Count());
    }
}
