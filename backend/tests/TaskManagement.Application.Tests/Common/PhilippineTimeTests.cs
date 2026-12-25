using TaskManagement.Application.Common;

namespace TaskManagement.Application.Tests.Common;

public class PhilippineTimeTests
{
    [Fact]
    public void The_day_turns_at_16_00_utc()
    {
        Assert.Equal(new DateOnly(2027, 1, 1), PhilippineTime.DateOf(new DateTimeOffset(2027, 1, 1, 15, 59, 59, TimeSpan.Zero)));
        Assert.Equal(new DateOnly(2027, 1, 2), PhilippineTime.DateOf(new DateTimeOffset(2027, 1, 1, 16, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void A_month_reads_as_its_first_day()
    {
        Assert.True(PhilippineTime.TryParseMonth("2027-01", out var first));
        Assert.Equal(new DateOnly(2027, 1, 1), first);
        Assert.Equal("2027-01", PhilippineTime.MonthText(first));
    }

    [Theory]
    [InlineData("2027-13")]
    [InlineData("2027-1")]
    [InlineData("2027-01-01")]
    [InlineData("")]
    [InlineData(null)]
    public void Anything_else_is_not_a_month(string? text) => Assert.False(PhilippineTime.TryParseMonth(text, out _));

    [Theory]
    [InlineData("2027-02-29")]
    [InlineData("01/02/2027")]
    [InlineData(null)]
    public void Anything_but_a_real_iso_date_is_not_a_day(string? text) => Assert.False(PhilippineTime.TryParseDay(text, out _));
}
