using System.Net;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Calendar;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Api.Tests;

public class DaysOffTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static DateOnly First => CalendarApi.NextMonth;

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, Guid team, string userId, DateOnly from, DateOnly? to = null, bool confirm = false) =>
        client.PostJsonAsync($"/api/calendar/{team}/days-off", new { userId, from = from.Iso(), to = to?.Iso(), confirm });

    private static Task<HttpResponseMessage> RemoveAsync(HttpClient client, Guid team, string userId, params DateOnly[] days) =>
        client.PostJsonAsync($"/api/calendar/{team}/days-off/remove", new { userId, dates = days.Select(d => d.Iso()) });

    private Task<List<DateOnly>> OffAsync(string userId) =>
        factory.WithDbAsync(db => db.DaysOff.Where(d => d.UserId == userId).OrderBy(d => d.Date).Select(d => d.Date).ToListAsync());

    [Fact]
    public async Task Days_off_are_added_once_and_removed_and_both_are_recorded()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(1);
        var person = people[0];

        Assert.Equal(new DaysOffSavedDto(1), await (await AddAsync(pm, team, person.Id, First.AddDays(1))).ReadAsAsync<DaysOffSavedDto>());
        Assert.Equal(new DaysOffSavedDto(2), await (await AddAsync(pm, team, person.Id, First, First.AddDays(2))).ReadAsAsync<DaysOffSavedDto>());
        Assert.Equal(new DaysOffSavedDto(0), await (await AddAsync(pm, team, person.Id, First, First.AddDays(2))).ReadAsAsync<DaysOffSavedDto>());
        Assert.Equal([First, First.AddDays(1), First.AddDays(2)], await OffAsync(person.Id));

        var removed = await RemoveAsync(pm, team, person.Id, First, First.AddDays(1));
        Assert.Equal(new DaysOffSavedDto(2), await removed.ReadAsAsync<DaysOffSavedDto>());
        Assert.Equal([First.AddDays(2)], await OffAsync(person.Id));

        var entries = await factory.CalendarEntriesAsync(team);
        Assert.Equal(["calendar.days_off_added", "calendar.days_off_added", "calendar.days_off_removed"], entries.Select(e => e.Action));
        Assert.StartsWith($"Added days off for {person.Name}: ", entries[0].Summary);
    }

    [Fact]
    public async Task Someone_already_assigned_is_taken_off_only_after_confirming_and_only_from_today_on()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(1);
        var person = people[0].Id;
        var today = CalendarApi.Today;
        await factory.AssignAsync(team, person, AssignmentSource.Manual, today.AddDays(-1), today, today.AddDays(1));

        var question = await (await AddAsync(pm, team, person, today.AddDays(-1), today.AddDays(1))).ReadConflictAsync();
        Assert.True(question.NeedsConfirmation);
        Assert.Equal([today.Iso(), today.AddDays(1).Iso()], question.Dates);
        Assert.Empty(await OffAsync(person));

        Assert.Equal(HttpStatusCode.OK, (await AddAsync(pm, team, person, today.AddDays(-1), today.AddDays(1), confirm: true)).StatusCode);
        Assert.Equal(today.AddDays(-1), Assert.Single(await factory.StoredAsync(team)).Date);
        Assert.Contains(Assert.Single(await factory.CalendarEntriesAsync(team)).Changes, c => c.Field == "Assignments removed");

        await RemoveAsync(pm, team, person, today, today.AddDays(1));
        Assert.Single(await factory.StoredAsync(team)); // taking the days off back does not assign them again
    }

    [Fact]
    public async Task Any_days_of_a_longer_leave_can_be_taken_back_and_the_rest_stays()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(2);
        var (person, other) = (people[0], people[1]);
        await AddAsync(pm, team, person.Id, First, First.AddDays(4));
        await AddAsync(pm, team, other.Id, First);

        var removed = await RemoveAsync(pm, team, person.Id, First, First.AddDays(1), First.AddDays(3), First.AddDays(9));

        Assert.Equal(new DaysOffSavedDto(3), await removed.ReadAsAsync<DaysOffSavedDto>()); // the last one was not a day off
        Assert.Equal([First.AddDays(2), First.AddDays(4)], await OffAsync(person.Id));
        Assert.Equal([First], await OffAsync(other.Id));
        var summary = (await factory.CalendarEntriesAsync(team))[^1].Summary;
        Assert.Matches($"^Removed days off for {person.Name}: .+ to .+; .+$", summary);

        async Task<string> Field(Task<HttpResponseMessage> response) => Assert.Single((await SettingsApi.ErrorsAsync(await response)).Keys);
        Assert.Equal("dates", await Field(RemoveAsync(pm, team, person.Id)));
        Assert.Equal("userId", await Field(RemoveAsync(pm, team, (await factory.CreatePersonAsync()).Id, First)));
        Assert.Equal("dates", await Field(pm.PostJsonAsync($"/api/calendar/{team}/days-off/remove", new { userId = person.Id, dates = new[] { "tomorrow" } })));
        Assert.Equal(2, (await OffAsync(person.Id)).Count);
    }

    [Fact]
    public async Task Bad_ranges_and_people_outside_the_team_are_refused()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(1);
        var stranger = await factory.CreatePersonAsync();
        async Task<string> Field(Task<HttpResponseMessage> response) => Assert.Single((await SettingsApi.ErrorsAsync(await response)).Keys);

        Assert.Equal("userId", await Field(AddAsync(pm, team, stranger.Id, First)));
        Assert.Equal("to", await Field(AddAsync(pm, team, people[0].Id, First, First.AddDays(-1))));
        Assert.Equal("to", await Field(AddAsync(pm, team, people[0].Id, First, First.AddDays(90))));
        Assert.Equal("to", await Field(AddAsync(pm, team, people[0].Id, First.AddMonths(12))));
        Assert.Equal("from", await Field(pm.PostJsonAsync($"/api/calendar/{team}/days-off", new { userId = people[0].Id, from = "tomorrow" })));
        Assert.Equal(new DaysOffSavedDto(90), await (await AddAsync(pm, team, people[0].Id, First, First.AddDays(89))).ReadAsAsync<DaysOffSavedDto>());
    }
}
