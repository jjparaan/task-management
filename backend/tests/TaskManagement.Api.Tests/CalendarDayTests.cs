using System.Net;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Calendar;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Api.Tests;

public class CalendarDayTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static DateOnly Day => CalendarApi.NextMonth.AddDays(4);

    [Fact]
    public async Task People_are_set_on_a_day_by_hand_and_the_change_is_recorded_by_name()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, name, people) = await factory.TeamOfAsync(3);
        var (a, b, c) = (people[0], people[1], people[2]);
        await factory.AssignAsync(team, a.Id, AssignmentSource.Auto, Day);
        await factory.AssignAsync(team, b.Id, AssignmentSource.Auto, Day);

        Assert.Equal(HttpStatusCode.NoContent, (await pm.SetDayAsync(team, Day, [b.Id, c.Id], [a.Id, b.Id])).StatusCode);

        Assert.Equal(new[] { (b.Id, AssignmentSource.Auto), (c.Id, AssignmentSource.Manual) }.Order(),
            (await factory.StoredAsync(team)).Select(x => (x.UserId, x.Source)).Order());
        var entry = Assert.Single(await factory.CalendarEntriesAsync(team));
        Assert.StartsWith($"Changed {name} on ", entry.Summary);
        var change = Assert.Single(entry.Changes);
        Assert.Equal((Line(a, b), Line(b, c)), (change.Before, change.After));

        static string Line(params (string Id, string Name)[] who) => string.Join(", ", who.Select(p => p.Name).Order(StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task A_day_someone_else_changed_meanwhile_is_not_overwritten()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(2);
        await pm.SetDayAsync(team, Day, [people[0].Id]);

        var conflict = await (await pm.SetDayAsync(team, Day, [people[1].Id], [])).ReadConflictAsync();

        Assert.Equal((UpdateCalendarDay.Stale, false), (conflict.Title, conflict.NeedsConfirmation));
        Assert.Equal(people[0].Id, Assert.Single(await factory.StoredAsync(team)).UserId);
    }

    [Fact]
    public async Task Two_people_saving_the_same_day_at_once_do_not_mix()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(2);

        var results = await Task.WhenAll(pm.SetDayAsync(team, Day, [people[0].Id]), pm.SetDayAsync(team, Day, [people[1].Id]));

        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], results.Select(r => r.StatusCode).Order());
        Assert.Single(await factory.StoredAsync(team));
    }

    [Fact]
    public async Task Only_active_members_who_are_free_that_day_can_be_added()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(3);
        var (off, inactive, elsewhere) = (people[0], people[1], people[2]);
        var stranger = await factory.CreatePersonAsync();
        var oldTeam = await factory.CreateTeamAsync();
        await pm.PostJsonAsync($"/api/calendar/{team}/days-off", new { userId = off.Id, from = Day.Iso() });
        await factory.WithDbAsync(db => db.Users.Where(u => u.Id == inactive.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.IsActive, false)));
        await factory.AssignAsync(oldTeam.Id, elsewhere.Id, AssignmentSource.Manual, Day);

        var expected = new Dictionary<string, string>
        {
            [off.Id] = $"{off.Name} is off that day.",
            [inactive.Id] = $"{inactive.Name}'s account is not active.",
            [elsewhere.Id] = $"{elsewhere.Name} was assigned that day in another team.",
            [stranger.Id] = "Someone chosen is not in this team. Refresh the page and choose again.",
        };
        foreach (var (id, message) in expected)
            Assert.Equal([message], (await SettingsApi.ErrorsAsync(await pm.SetDayAsync(team, Day, [id])))["userIds"]);
        Assert.Empty(await factory.StoredAsync(team));
    }

    [Fact]
    public async Task A_past_day_can_be_corrected_and_someone_who_left_since_may_stay_on_it()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(1);
        var former = await factory.CreatePersonAsync();
        var yesterday = CalendarApi.Today.AddDays(-1);
        await factory.AssignAsync(team, former.Id, AssignmentSource.Auto, yesterday);

        Assert.Equal(HttpStatusCode.NoContent, (await pm.SetDayAsync(team, yesterday, [former.Id, people[0].Id], [former.Id])).StatusCode);

        Assert.Equal(2, (await factory.StoredAsync(team)).Count);
    }

    [Fact]
    public async Task Bad_dates_and_missing_lists_are_refused()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(1);
        var lastDay = CalendarApi.NextMonth.AddMonths(12).AddDays(-1);

        Assert.Equal(HttpStatusCode.NoContent, (await pm.SetDayAsync(team, lastDay, [people[0].Id])).StatusCode);
        Assert.Equal(["date"], (await SettingsApi.ErrorsAsync(await pm.SetDayAsync(team, lastDay.AddDays(1), [people[0].Id]))).Keys);
        Assert.Equal(["date"], (await SettingsApi.ErrorsAsync(
            await pm.PutJsonAsync($"/api/calendar/{team}/days/2027-02-30", new { userIds = Array.Empty<string>(), expectedUserIds = Array.Empty<string>() }))).Keys);
        Assert.Equal(new[] { "expectedUserIds", "userIds" }, (await SettingsApi.ErrorsAsync(
            await pm.PutJsonAsync($"/api/calendar/{team}/days/{Day.Iso()}", new { }))).Keys.Order());
    }

    [Fact]
    public async Task Saving_the_same_names_records_nothing()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(1);
        await pm.SetDayAsync(team, Day, [people[0].Id]);

        Assert.Equal(HttpStatusCode.NoContent, (await pm.SetDayAsync(team, Day, [people[0].Id], [people[0].Id])).StatusCode);

        Assert.Single(await factory.CalendarEntriesAsync(team));
    }
}
