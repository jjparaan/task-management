using System.Net;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Calendar;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Api.Tests;

/// <summary>Someone suddenly cannot come: who is offered to cover, and what one save changes.</summary>
public class UnexpectedLeaveTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static DateOnly First => CalendarApi.NextMonth;

    private static async Task<List<LeaveDayDto>> OfferAsync(HttpClient client, Guid team, string userId, DateOnly from, DateOnly to) =>
        await (await client.GetAsync($"/api/calendar/{team}/unexpected-leave?userId={userId}&from={from.Iso()}&to={to.Iso()}")).ReadAsAsync<List<LeaveDayDto>>();

    private static Task<HttpResponseMessage> SaveAsync(HttpClient client, Guid team, string userId, DateOnly from, DateOnly to, params (DateOnly Date, string? UserId)[] covers) =>
        client.PostJsonAsync($"/api/calendar/{team}/unexpected-leave",
            new { userId, from = from.Iso(), to = to.Iso(), covers = covers.Select(c => new { date = c.Date.Iso(), userId = c.UserId }) });

    private Task<List<DayOff>> OffAsync(string userId) => factory.WithDbAsync(db => db.DaysOff.Where(d => d.UserId == userId).OrderBy(d => d.Date).ToListAsync());

    [Fact]
    public async Task Free_members_are_offered_fewest_days_first_and_suggestions_take_turns()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(4);
        var (away, busy, off, idle) = (people[0].Id, people[1].Id, people[2].Id, people[3].Id);
        await factory.AssignAsync(team, away, AssignmentSource.Auto, First, First.AddDays(1), First.AddDays(2));
        await factory.AssignAsync(team, busy, AssignmentSource.Auto, First.AddDays(5));
        await pm.PostJsonAsync($"/api/calendar/{team}/days-off", new { userId = off, from = First.Iso(), to = First.AddDays(2).Iso() });

        var days = await OfferAsync(pm, team, away, First, First.AddDays(3));

        Assert.Equal([First, First.AddDays(1), First.AddDays(2)], days.Select(d => d.Date));
        Assert.All(days, d => Assert.Equal([(idle, 0), (busy, 1)], d.Free.Select(f => (f.UserId, f.Days))));
        Assert.Equal(idle, days[0].SuggestedUserId);
        Assert.Contains(busy, days.Select(d => d.SuggestedUserId));
    }

    [Fact]
    public async Task A_day_with_enough_people_left_or_nobody_free_has_no_suggestion()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(4);
        await factory.AssignAsync(team, people[0].Id, AssignmentSource.Manual, First, First.AddDays(1));
        await factory.AssignAsync(team, people[1].Id, AssignmentSource.Manual, First);
        await factory.AssignAsync(team, people[2].Id, AssignmentSource.Manual, First);
        foreach (var person in people.Skip(1))
            await pm.PostJsonAsync($"/api/calendar/{team}/days-off", new { userId = person.Id, from = First.AddDays(1).Iso() });

        var days = await OfferAsync(pm, team, people[0].Id, First, First.AddDays(1));

        Assert.Equal(2, (await pm.CalendarAsync(team, First)).MembersPerDay);
        Assert.Null(days[0].SuggestedUserId);
        Assert.Equal(people[3].Id, Assert.Single(days[0].Free).UserId);
        Assert.Null(days[1].SuggestedUserId);
        Assert.Empty(days[1].Free);
    }

    [Fact]
    public async Task One_save_records_the_leave_takes_them_off_and_puts_the_cover_on()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(2);
        var (away, cover) = (people[0], people[1]);
        await factory.AssignAsync(team, away.Id, AssignmentSource.Auto, First, First.AddDays(1), First.AddDays(4));

        var saved = await (await SaveAsync(pm, team, away.Id, First, First.AddDays(2), (First, cover.Id), (First.AddDays(1), null))).ReadAsAsync<LeaveSavedDto>();

        Assert.Equal(new LeaveSavedDto(3, 1), saved);
        Assert.All(await OffAsync(away.Id), d => Assert.Equal(DayOffKind.Unexpected, d.Kind));
        var stored = (await factory.StoredAsync(team)).OrderBy(a => a.Date).Select(a => (a.Date, a.UserId, a.Source));
        Assert.Equal([(First, cover.Id, AssignmentSource.Manual), (First.AddDays(4), away.Id, AssignmentSource.Auto)], stored);
        var day = (await pm.CalendarAsync(team, First)).Days[0];
        Assert.Equal([away.Id], day.DaysOff!);
        Assert.Equal([away.Id], day.OnLeave!);

        var entry = Assert.Single(await factory.CalendarEntriesAsync(team));
        Assert.Equal("calendar.unexpected_leave_added", entry.Action);
        var change = Assert.Single(entry.Changes);
        Assert.Contains(cover.Name, change.After);
        Assert.Contains("nobody", change.After);

        await pm.PostJsonAsync($"/api/calendar/{team}/days-off/remove", new { userId = away.Id, dates = Enumerable.Range(0, 3).Select(i => First.AddDays(i).Iso()) });
        Assert.Empty(await OffAsync(away.Id));
        Assert.Equal(2, (await factory.StoredAsync(team)).Count); // the cover stays
        Assert.StartsWith("Removed unexpected leave for ", (await factory.CalendarEntriesAsync(team))[1].Summary);
    }

    [Fact]
    public async Task Planned_days_off_stay_planned_and_are_not_marked_as_leave()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(1);
        await pm.PostJsonAsync($"/api/calendar/{team}/days-off", new { userId = people[0].Id, from = First.Iso() });

        Assert.Equal(new LeaveSavedDto(0, 0), await (await SaveAsync(pm, team, people[0].Id, First, First)).ReadAsAsync<LeaveSavedDto>());
        Assert.Equal(new LeaveSavedDto(1, 0), await (await SaveAsync(pm, team, people[0].Id, First, First.AddDays(1))).ReadAsAsync<LeaveSavedDto>());

        Assert.Equal([DayOffKind.Planned, DayOffKind.Unexpected], (await OffAsync(people[0].Id)).Select(d => d.Kind));
        var days = (await pm.CalendarAsync(team, First)).Days;
        Assert.Empty(days[0].OnLeave!);
        Assert.Single(days[0].DaysOff!);
    }

    [Fact]
    public async Task A_calendar_that_changed_or_a_cover_who_is_not_free_is_refused_and_nothing_is_saved()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(3);
        var stranger = await factory.CreatePersonAsync();
        var away = people[0].Id;
        await factory.AssignAsync(team, away, AssignmentSource.Manual, First);
        await factory.AssignAsync(team, people[1].Id, AssignmentSource.Manual, First);

        foreach (var covers in new (DateOnly, string?)[][]
                 {
                     [], [(First.AddDays(1), people[2].Id)], [(First, people[2].Id), (First, null)], [(First, people[1].Id)], [(First, away)], [(First, stranger.Id)],
                 })
        {
            var refused = await SaveAsync(pm, team, away, First, First, covers);
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        }

        Assert.Empty(await OffAsync(away));
        Assert.Equal(2, (await factory.StoredAsync(team)).Count);
    }

    [Fact]
    public async Task It_starts_today_at_the_earliest()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(1);
        var today = CalendarApi.Today;

        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(pm, team, people[0].Id, today, today)).StatusCode);
        Assert.Equal(["from"], (await SettingsApi.ErrorsAsync(await SaveAsync(pm, team, people[0].Id, today.AddDays(-1), today))).Keys);
        Assert.Equal(["covers"], (await SettingsApi.ErrorsAsync(await pm.PostJsonAsync(
            $"/api/calendar/{team}/unexpected-leave", new { userId = people[0].Id, from = today.Iso() }))).Keys);
    }
}
