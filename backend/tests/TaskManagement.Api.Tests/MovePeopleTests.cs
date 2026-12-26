using System.Net;
using TaskManagement.Application.Calendar;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Api.Tests;

/// <summary>Names dragged to another day or swapped, on the saved calendar and on a plan.</summary>
public class MovePeopleTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>A Monday next month, so that the days after it are ordinary ones.</summary>
    private static DateOnly Mon => Enumerable.Range(0, 7).Select(CalendarApi.NextMonth.AddDays).First(d => d.DayOfWeek == DayOfWeek.Monday);
    private static DateOnly Tue => Mon.AddDays(1);

    private static object Day(DateOnly date, string[] expected, string[] people) => new { date = date.Iso(), expectedUserIds = expected, userIds = people };

    private static Task<HttpResponseMessage> MoveAsync(HttpClient client, Guid team, params object[] days) => client.PutJsonAsync($"/api/calendar/{team}/days", new { days });

    private static object Note(string userId, DateOnly from, DateOnly to, string? reason = null, string? swapWith = null) =>
        new { userId, from = from.Iso(), to = to.Iso(), swapWith, reason };

    private static Task<HttpResponseMessage> MoveAsync(HttpClient client, Guid team, object[] days, params object[] notes) =>
        client.PutJsonAsync($"/api/calendar/{team}/days", new { days, notes });

    private static async Task<CalendarDto> MonthAsync(HttpClient client, Guid team) =>
        await (await client.GetAsync($"/api/calendar/{team}?month={Mon:yyyy-MM}")).ReadAsAsync<CalendarDto>();

    private async Task<List<(DateOnly, string, AssignmentSource)>> StoredAsync(Guid team) =>
        (await factory.StoredAsync(team)).Select(a => (a.Date, a.UserId, a.Source)).Order().ToList();

    [Fact]
    public async Task A_swap_is_saved_in_one_go_as_set_by_hand_and_recorded_day_by_day()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, name, people) = await factory.TeamOfAsync(3);
        var (a, b, c) = (people[0], people[1], people[2]);
        await factory.AssignAsync(team, a.Id, AssignmentSource.Auto, Mon);
        await factory.AssignAsync(team, b.Id, AssignmentSource.Auto, Tue);
        await factory.AssignAsync(team, c.Id, AssignmentSource.Auto, Mon);

        var saved = await MoveAsync(pm, team, Day(Mon, [a.Id, c.Id], [b.Id, c.Id]), Day(Tue, [b.Id], [a.Id]));

        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        Assert.Equal(new[] { (Mon, b.Id, AssignmentSource.Manual), (Mon, c.Id, AssignmentSource.Auto), (Tue, a.Id, AssignmentSource.Manual) }.Order(), await StoredAsync(team));
        var entry = Assert.Single(await factory.CalendarEntriesAsync(team));
        Assert.Equal(("calendar.people_moved", $"Moved people in {Mon:MMMM yyyy} for {name}"), (entry.Action, entry.Summary));
        Assert.Equal((b.Name, a.Name), (entry.Changes[1].Before, entry.Changes[1].After));
        Assert.Equal(2, entry.Changes.Count);
    }

    [Fact]
    public async Task Why_a_name_was_moved_is_kept_with_the_calendar_and_in_the_audit_log_and_only_managers_see_it()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (member, memberId) = await factory.SignedInPersonAsync();
        var (a, b) = (await factory.CreatePersonAsync(), await factory.CreatePersonAsync());
        var team = (await factory.CreateTeamAsync(members: [a.Id, b.Id, memberId])).Id;
        await factory.AssignAsync(team, a.Id, AssignmentSource.Manual, Mon);
        await factory.AssignAsync(team, b.Id, AssignmentSource.Manual, Tue);

        await MoveAsync(pm, team, [Day(Mon, [a.Id], [b.Id]), Day(Tue, [b.Id], [a.Id])], Note(a.Id, Mon, Tue, "  Training on Monday ", b.Id));
        var saved = await MoveAsync(pm, team, [Day(Tue, [a.Id], []), Day(Tue.AddDays(1), [], [a.Id])], Note(a.Id, Tue, Tue.AddDays(1), " "));

        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        var notes = (await MonthAsync(pm, team)).Notes!;
        Assert.Equal(
            [(a.Name, Mon, Tue, b.Id, b.Name, "Training on Monday"), (a.Name, Tue, Tue.AddDays(1), null, null, null)],
            notes.Select(n => (n.Name, n.From, n.To, n.SwapWith, n.SwapName, n.Reason)));
        Assert.All(notes, n => Assert.NotEqual("", n.By));
        Assert.Null((await MonthAsync(member, team)).Notes);
        var entries = await factory.CalendarEntriesAsync(team);
        Assert.Equal("Training on Monday", Assert.Single(entries[0].Changes, c => c.Field == $"Reason for swapping {a.Name} and {b.Name}").After);
        Assert.DoesNotContain(entries[1].Changes, c => c.Field.StartsWith("Reason"));
    }

    [Fact]
    public async Task A_note_that_is_too_long_or_about_something_else_is_refused_and_nothing_is_saved()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(1);
        var id = people[0].Id;
        await factory.AssignAsync(team, id, AssignmentSource.Manual, Mon);
        async Task<string> ErrorAsync(object note) =>
            Assert.Single((await SettingsApi.ErrorsAsync(await MoveAsync(pm, team, [Day(Mon, [id], []), Day(Tue, [], [id])], note)))["notes"]);

        Assert.Contains("200 characters", await ErrorAsync(Note(id, Mon, Tue, new string('a', 201))));
        foreach (var note in new[] { Note("nobody", Mon, Tue), Note(id, Mon, Mon), Note(id, Mon, Mon.AddMonths(1)), Note(id, Mon, Tue, null, id), new { userId = id } })
            Assert.Contains("could not be read", await ErrorAsync(note));
        Assert.Equal(Mon, Assert.Single(await factory.StoredAsync(team)).Date);
        Assert.Empty((await MonthAsync(pm, team)).Notes!);
    }

    [Fact]
    public async Task Nothing_is_saved_when_one_of_the_days_has_changed_meanwhile()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(2);
        await factory.AssignAsync(team, people[0].Id, AssignmentSource.Manual, Mon);
        await factory.AssignAsync(team, people[1].Id, AssignmentSource.Manual, Tue);
        var before = await StoredAsync(team);

        var conflict = await (await MoveAsync(pm, team, Day(Mon, [people[0].Id], []), Day(Tue, [], [people[0].Id]))).ReadConflictAsync();

        Assert.Equal((MovePeople.Stale, false), (conflict.Title, conflict.NeedsConfirmation));
        Assert.Equal(before, await StoredAsync(team));
    }

    [Fact]
    public async Task Someone_off_booked_elsewhere_or_not_in_the_team_and_days_out_of_reach_are_refused()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(2);
        var (off, booked) = (people[0], people[1]);
        await pm.PostJsonAsync($"/api/calendar/{team}/days-off", new { userId = off.Id, from = Tue.Iso() });
        await factory.AssignAsync((await factory.CreateTeamAsync()).Id, booked.Id, AssignmentSource.Manual, Tue);
        var stranger = await factory.CreatePersonAsync();
        async Task<string> ErrorAsync(params object[] days) => Assert.Single((await SettingsApi.ErrorsAsync(await MoveAsync(pm, team, days)))["days"]);

        Assert.StartsWith($"{off.Name} is off on ", await ErrorAsync(Day(Tue, [], [off.Id])));
        Assert.EndsWith("in another team.", await ErrorAsync(Day(Tue, [], [booked.Id])));
        Assert.Contains("not in this team", await ErrorAsync(Day(Tue, [], [stranger.Id])));
        Assert.Contains("has passed", await ErrorAsync(Day(CalendarApi.Today.AddDays(-1), [], [booked.Id])));
        Assert.StartsWith("Choose a date up to ", await ErrorAsync(Day(Mon.AddMonths(13), [], [booked.Id])));
        Assert.Contains("one month", await ErrorAsync(Day(Mon, [], []), Day(Mon.AddMonths(1), [], [])));
        Assert.Contains("once", await ErrorAsync(Day(Mon, [], []), Day(Mon, [], [])));
        Assert.Contains("missing", await ErrorAsync(new { date = "tomorrow" }));
        Assert.Empty(await factory.StoredAsync(team));
    }

    [Fact]
    public async Task Moves_made_on_a_plan_are_saved_with_it_and_only_those_count_as_set_by_hand()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(4);
        await factory.AssignAsync(team, people[0].Id, AssignmentSource.Auto, Mon); // a plan that starts over may take this back
        object Plan(string? fingerprint, params object[] moves) =>
            new { month = $"{Mon:yyyy-MM}", includeWeekends = false, includeHolidays = false, mode = "StartOver", fingerprint, moves };
        var preview = await (await pm.PostJsonAsync($"/api/calendar/{team}/auto-assign/preview", Plan(null))).ReadAsAsync<AutoAssignPreviewDto>();

        // What the plan leaves on Monday and Tuesday; then Monday gets everyone and Tuesday nobody.
        var planned = preview.Added.Select(p => (p.Date, p.UserId)).ToList();
        if (preview.Removed.Count == 0) planned.Add((Mon, people[0].Id));
        string[] On(DateOnly day) => planned.Where(p => p.Date == day).Select(p => p.UserId).ToArray();
        var everyone = people.Select(p => p.Id).ToArray();

        var stale = await pm.PostJsonAsync($"/api/calendar/{team}/auto-assign", Plan(preview.Fingerprint, Day(Mon, everyone, []), Day(Tue, On(Tue), [])));
        Assert.Equal(AutoAssign.Stale, (await stale.ReadConflictAsync()).Title);
        var saved = await pm.PostJsonAsync($"/api/calendar/{team}/auto-assign", Plan(preview.Fingerprint, Day(Mon, On(Mon), everyone), Day(Tue, On(Tue), [])));

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var stored = await factory.StoredAsync(team);
        Assert.Equal(everyone.Order(), stored.Where(a => a.Date == Mon).Select(a => a.UserId).Order());
        Assert.Equal(everyone.Except(On(Mon)).Order(), stored.Where(a => a.Date == Mon && a.Source == AssignmentSource.Manual).Select(a => a.UserId).Order());
        Assert.DoesNotContain(stored, a => a.Date == Tue);
        Assert.All(stored.Where(a => a.Date != Mon), a => Assert.Equal(AssignmentSource.Auto, a.Source));
        Assert.Equal(planned.Count(p => p.Date != Mon && p.Date != Tue), stored.Count(a => a.Date != Mon));
        Assert.Contains(Assert.Single(await factory.CalendarEntriesAsync(team)).Changes, c => c.Field.StartsWith("Tue, ") && c.After is null);
    }

    [Fact]
    public async Task Someone_a_plan_takes_off_can_be_put_back_on_the_same_day()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(2);
        var person = people[0].Id;
        var saturday = Mon.AddDays(5);
        await factory.AssignAsync(team, person, AssignmentSource.Auto, saturday); // left out by a plan without weekends
        object Plan(string? fingerprint, params object[] moves) => new { month = $"{Mon:yyyy-MM}", mode = "StartOver", fingerprint, moves };
        var preview = await (await pm.PostJsonAsync($"/api/calendar/{team}/auto-assign/preview", Plan(null))).ReadAsAsync<AutoAssignPreviewDto>();
        Assert.Contains(preview.Removed, r => r.Date == saturday);

        var saved = await pm.PostJsonAsync($"/api/calendar/{team}/auto-assign", new
        {
            month = $"{Mon:yyyy-MM}", mode = "StartOver", fingerprint = preview.Fingerprint,
            moves = new[] { Day(saturday, [], [person]) }, notes = new[] { Note(person, Mon, saturday, "Asked for it") },
        });

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal((saturday, person, AssignmentSource.Manual), Assert.Single(await StoredAsync(team), a => a.Item1 == saturday));
        Assert.Equal("Asked for it", Assert.Single((await MonthAsync(pm, team)).Notes!).Reason);
    }
}
