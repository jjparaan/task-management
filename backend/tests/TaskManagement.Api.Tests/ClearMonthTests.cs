using System.Net;
using TaskManagement.Application.Calendar;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Api.Tests;

public class ClearMonthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static DateOnly First => CalendarApi.NextMonth;

    private static Task<HttpResponseMessage> ClearAsync(HttpClient client, Guid team, int? expected, string? month = null) =>
        client.PostJsonAsync($"/api/calendar/{team}/clear", new { month = month ?? First.ToString("yyyy-MM"), expected });

    [Fact]
    public async Task Everyone_goes_from_that_month_set_by_hand_or_not_and_nothing_else_does()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, name, people) = await factory.TeamOfAsync(2);
        var (other, _, others) = await factory.TeamOfAsync(1);
        await factory.AssignAsync(team, people[0].Id, AssignmentSource.Manual, First, First.AddMonths(1).AddDays(-1), First.AddMonths(1));
        await factory.AssignAsync(team, people[1].Id, AssignmentSource.Auto, First.AddDays(2));
        await factory.AssignAsync(other, others[0].Id, AssignmentSource.Manual, First);
        var off = First.AddDays(5);
        Assert.Equal(HttpStatusCode.OK, (await pm.PostJsonAsync($"/api/calendar/{team}/days-off",
            new { userId = people[0].Id, from = off.Iso(), to = off.Iso(), confirm = false })).StatusCode);

        var cleared = await (await ClearAsync(pm, team, 3)).ReadAsAsync<MonthClearedDto>();

        Assert.Equal(3, cleared.Removed);
        Assert.Equal(First.AddMonths(1), Assert.Single(await factory.StoredAsync(team)).Date);
        Assert.Single(await factory.StoredAsync(other));
        Assert.Equal([people[0].Id], (await pm.CalendarAsync(team, First)).Days.Single(d => d.Date == off).DaysOff!);
        var entry = (await factory.CalendarEntriesAsync(team)).Last();
        Assert.Equal($"Cleared {First:MMMM yyyy} for {name}", entry.Summary);
        var change = Assert.Single(entry.Changes);
        Assert.Contains(people[0].Name, change.After);
        Assert.Contains(people[1].Name, change.After);
    }

    [Fact]
    public async Task Today_and_earlier_days_stay()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(1);
        var today = CalendarApi.Today;
        var month = new DateOnly(today.Year, today.Month, 1);
        var days = Enumerable.Range(0, DateTime.DaysInMonth(today.Year, today.Month)).Select(month.AddDays).ToArray();
        await factory.AssignAsync(team, people[0].Id, AssignmentSource.Auto, days);

        Assert.Equal(HttpStatusCode.OK, (await ClearAsync(pm, team, days.Count(d => d > today), today.ToString("yyyy-MM"))).StatusCode);

        Assert.Equal(days.Where(d => d <= today), (await factory.StoredAsync(team)).Select(a => a.Date));
    }

    [Fact]
    public async Task Nothing_is_removed_when_the_calendar_is_not_what_was_shown()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(2);
        await factory.AssignAsync(team, people[0].Id, AssignmentSource.Manual, First, First.AddDays(1));

        Assert.Equal(ClearMonth.Stale, (await (await ClearAsync(pm, team, 1)).ReadConflictAsync()).Title);

        Assert.Equal(2, (await factory.StoredAsync(team)).Count);
        Assert.Empty(await factory.CalendarEntriesAsync(team));
    }

    [Fact]
    public async Task An_empty_month_is_no_change_and_is_not_recorded()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, _) = await factory.TeamOfAsync(1);

        Assert.Equal(0, (await (await ClearAsync(pm, team, 0)).ReadAsAsync<MonthClearedDto>()).Removed);

        Assert.Empty(await factory.CalendarEntriesAsync(team));
    }

    [Fact]
    public async Task The_month_and_the_number_are_required()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, _) = await factory.TeamOfAsync(1);

        Assert.Equal(["expected", "month"], (await SettingsApi.ErrorsAsync(await ClearAsync(pm, team, null, "soon"))).Keys.Order());
    }
}
