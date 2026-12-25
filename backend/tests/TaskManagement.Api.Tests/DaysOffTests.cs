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

        var removed = await pm.DeleteAsync($"/api/calendar/{team}/days-off?userId={person.Id}&from={First.Iso()}&to={First.AddDays(1).Iso()}");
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

        await pm.DeleteAsync($"/api/calendar/{team}/days-off?userId={person}&from={today.Iso()}&to={today.AddDays(1).Iso()}");
        Assert.Single(await factory.StoredAsync(team)); // taking the days off back does not assign them again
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
