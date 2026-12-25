using System.Net;
using Microsoft.Extensions.DependencyInjection;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Calendar;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Api.Tests;

public class AutoAssignTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static DateOnly First => CalendarApi.NextMonth;

    private static object Plan(string? fingerprint = null, string mode = "FillEmpty", bool weekends = false, bool holidays = false, DateOnly? month = null) =>
        new { month = (month ?? First).ToString("yyyy-MM"), includeWeekends = weekends, includeHolidays = holidays, mode, fingerprint };

    private static Task<HttpResponseMessage> PreviewResponseAsync(HttpClient pm, Guid team, object plan) => pm.PostJsonAsync($"/api/calendar/{team}/auto-assign/preview", plan);

    private static async Task<AutoAssignPreviewDto> PreviewAsync(HttpClient pm, Guid team, object? plan = null) =>
        await (await PreviewResponseAsync(pm, team, plan ?? Plan())).ReadAsAsync<AutoAssignPreviewDto>();

    private static Task<HttpResponseMessage> SaveAsync(HttpClient pm, Guid team, object plan) => pm.PostJsonAsync($"/api/calendar/{team}/auto-assign", plan);

    private static List<DateOnly> Weekdays =>
        Enumerable.Range(0, DateTime.DaysInMonth(First.Year, First.Month)).Select(First.AddDays).Where(d => !AutoAssignPlanner.IsWeekend(d)).ToList();

    [Fact]
    public async Task What_the_preview_shows_is_what_is_saved_and_the_preview_itself_stores_nothing()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, name, people) = await factory.TeamOfAsync(5);

        var preview = await PreviewAsync(pm, team);
        Assert.Empty(await factory.StoredAsync(team));
        Assert.Empty(await factory.CalendarEntriesAsync(team));
        Assert.Equal(Weekdays, preview.Added.Select(a => a.Date).Distinct());
        Assert.InRange(preview.Totals.Max(t => t.Days) - preview.Totals.Min(t => t.Days), 0, 1);
        Assert.Equal((0, 0), (preview.ShortDays.Count, preview.Removed.Count));

        var saved = await (await SaveAsync(pm, team, Plan(preview.Fingerprint))).ReadAsAsync<AutoAssignSavedDto>();

        Assert.Equal(new AutoAssignSavedDto(Weekdays.Count * 2, 0), saved);
        var stored = await factory.StoredAsync(team);
        Assert.Equal(preview.Added.Select(a => (a.Date, a.UserId)).Order(), stored.Select(a => (a.Date, a.UserId)).Order());
        Assert.All(stored, a => Assert.Equal(AssignmentSource.Auto, a.Source));
        var entry = Assert.Single(await factory.CalendarEntriesAsync(team));
        Assert.Equal($"Auto-assigned {First:MMMM yyyy} for {name}", entry.Summary);
        Assert.Contains(entry.Changes, c => c.Field == "Mode" && c.After == "Fill empty places");
        Assert.Contains(entry.Changes, c => c.Field == people[0].Name && c.Before == "0" && c.After == preview.Totals.Single(t => t.UserId == people[0].Id).Days.ToString());
    }

    [Fact]
    public async Task A_plan_is_not_saved_when_the_calendar_changed_after_the_preview()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(3);
        var preview = await PreviewAsync(pm, team);
        await pm.SetDayAsync(team, Weekdays[0], people.Select(p => p.Id).ToArray());

        Assert.Equal(AutoAssign.Stale, (await (await SaveAsync(pm, team, Plan(preview.Fingerprint))).ReadConflictAsync()).Title);
        Assert.Equal(3, (await factory.StoredAsync(team)).Count);
        Assert.Equal(["fingerprint"], (await SettingsApi.ErrorsAsync(await SaveAsync(pm, team, Plan()))).Keys);
    }

    [Fact]
    public async Task Saving_the_same_plan_twice_at_once_fills_the_month_once()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, _) = await factory.TeamOfAsync(4);
        var plan = Plan((await PreviewAsync(pm, team)).Fingerprint);

        var results = await Task.WhenAll(SaveAsync(pm, team, plan), SaveAsync(pm, team, plan));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], results.Select(r => r.StatusCode).Order());
        Assert.All((await factory.StoredAsync(team)).GroupBy(a => a.Date), day => Assert.Equal(2, day.Count()));
    }

    [Fact]
    public async Task Filling_empty_places_keeps_every_row_and_starting_over_keeps_days_set_by_hand()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(4);
        await factory.AssignAsync(team, people[0].Id, AssignmentSource.Manual, Weekdays[0], Weekdays[1]);
        await factory.AssignAsync(team, people[0].Id, AssignmentSource.Auto, Weekdays.Skip(2).Take(12).ToArray()); // an uneven start
        var before = await factory.StoredAsync(team);

        await SaveAsync(pm, team, Plan((await PreviewAsync(pm, team)).Fingerprint));
        var filled = await factory.StoredAsync(team);
        Assert.Equal(before.Select(a => a.Id).Order(), filled.Select(a => a.Id).Intersect(before.Select(b => b.Id)).Order());
        Assert.Equal(Weekdays.Count * 2, filled.Count);

        var preview = await PreviewAsync(pm, team, Plan(mode: "StartOver"));
        Assert.NotEmpty(preview.Removed);
        Assert.Empty(preview.Added.Select(a => (a.Date, a.UserId)).Intersect(preview.Removed.Select(a => (a.Date, a.UserId))));
        Assert.Equal(14, preview.Totals.Single(t => t.UserId == people[0].Id).DaysBefore);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(pm, team, Plan(preview.Fingerprint, "StartOver"))).StatusCode);

        var after = await factory.StoredAsync(team);
        Assert.Equal([Weekdays[0], Weekdays[1]], after.Where(a => a.Source == AssignmentSource.Manual).Select(a => a.Date));
        var totals = after.GroupBy(a => a.UserId).Select(g => g.Count()).ToList();
        Assert.InRange(totals.Max() - totals.Min(), 0, 1);
        Assert.Equal(preview.Totals.Select(t => (t.UserId, t.Days)).Order(), after.GroupBy(a => a.UserId).Select(g => (g.Key, g.Count())).Order());
    }

    [Fact]
    public async Task Starting_over_in_the_middle_of_a_month_leaves_today_and_earlier_alone()
    {
        var (team, name, people) = await factory.TeamOfAsync(3);
        DateOnly Jan(int day) => new(2027, 1, day);
        await factory.AssignAsync(team, people[0].Id, AssignmentSource.Auto, Jan(4), Jan(14), Jan(15), Jan(18), Jan(19));
        var clock = new FixedClock(new DateTimeOffset(2027, 1, 15, 9, 0, 0, TimeSpan.FromHours(8)));

        using var scope = factory.Services.CreateScope();
        var get = scope.ServiceProvider;
        var db = get.GetRequiredService<IAppDbContext>();
        var builder = new AutoAssignBuilder(db, get.GetRequiredService<IIdentityService>(), get.GetRequiredService<ISystemSettings>(), clock);
        var access = get.GetRequiredService<TeamAccess>();
        var caller = new CurrentUser(await factory.UserIdAsync(ApiFactory.PmUsername), ApiFactory.PmUsername, "PM", [Roles.PM]);
        var request = new AutoAssignRequest("2027-01", false, false, AutoAssignMode.StartOver);
        var preview = (await new GetAutoAssignPreview(access, builder).ExecuteAsync(team, request, caller)).Value;
        var saved = await new AutoAssign(db, access, builder, clock, get.GetRequiredService<IAuditLog>())
            .ExecuteAsync(team, request with { Fingerprint = preview.Fingerprint }, caller);

        Assert.True(saved.IsSuccess);
        var stored = await factory.StoredAsync(team);
        Assert.Equal([Jan(4), Jan(14), Jan(15)], stored.Where(a => a.Date <= Jan(15)).Select(a => a.Date));
        Assert.Equal(Enumerable.Range(16, 16).Select(Jan).Where(d => !AutoAssignPlanner.IsWeekend(d)), stored.Where(a => a.Date > Jan(15)).Select(a => a.Date).Distinct());
        Assert.Equal($"Auto-assigned January 2027 for {name}", Assert.Single(await factory.CalendarEntriesAsync(team)).Summary);
    }

    [Fact]
    public async Task Days_off_and_days_in_another_team_are_worked_around()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, people) = await factory.TeamOfAsync(3);
        var oldTeam = await factory.CreateTeamAsync();
        await pm.PostJsonAsync($"/api/calendar/{team}/days-off", new { userId = people[0].Id, from = First.Iso(), to = First.AddDays(9).Iso() });
        await factory.AssignAsync(oldTeam.Id, people[1].Id, AssignmentSource.Manual, Weekdays[^1]);

        var preview = await PreviewAsync(pm, team);

        Assert.DoesNotContain(preview.Added, a => a.UserId == people[0].Id && a.Date <= First.AddDays(9));
        Assert.DoesNotContain(preview.Added, a => a.UserId == people[1].Id && a.Date == Weekdays[^1]);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(pm, team, Plan(preview.Fingerprint))).StatusCode);
    }

    [Fact]
    public async Task Weekends_and_holidays_are_filled_only_when_switched_on()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var month = First.AddMonths(1); // this class's other tests expect no holiday next month
        var holiday = Enumerable.Range(0, 7).Select(month.AddDays).First(d => !AutoAssignPlanner.IsWeekend(d));
        await factory.WithDbAsync(async db =>
        {
            db.Holidays.Add(new Holiday { Date = holiday, Name = "Holiday" });
            await db.SaveChangesAsync();
        });
        var (team, _, _) = await factory.TeamOfAsync(3);
        async Task<(bool Weekend, bool Holiday)> Fills(bool weekends, bool holidays)
        {
            var days = (await PreviewAsync(pm, team, Plan(weekends: weekends, holidays: holidays, month: month))).Added.Select(a => a.Date).ToHashSet();
            return (days.Any(AutoAssignPlanner.IsWeekend), days.Contains(holiday));
        }

        Assert.Equal((false, false), await Fills(false, false));
        Assert.Equal((true, false), await Fills(true, false));
        Assert.Equal((false, true), await Fills(false, true));
        Assert.Equal((true, true), await Fills(true, true));
    }

    [Fact]
    public async Task Changing_the_number_per_day_leaves_saved_days_and_tops_them_up_next_time()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, _) = await factory.TeamOfAsync(4);
        await SaveAsync(pm, team, Plan((await PreviewAsync(pm, team)).Fingerprint));
        var before = (await factory.StoredAsync(team)).Select(a => a.Id).ToList();

        await using var _ = await SettingsApi.OverrideAsync(await factory.ClientAsync(Roles.SuperAdmin), SettingNames.MembersPerDay, "3");
        Assert.Equal(before, (await factory.StoredAsync(team)).Select(a => a.Id));
        await SaveAsync(pm, team, Plan((await PreviewAsync(pm, team)).Fingerprint));

        var after = await factory.StoredAsync(team);
        Assert.Subset(after.Select(a => a.Id).ToHashSet(), before.ToHashSet());
        Assert.All(after.GroupBy(a => a.Date), day => Assert.Equal(3, day.Count()));
    }

    [Fact]
    public async Task Too_few_members_leaves_days_short_and_says_which()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, _) = await factory.TeamOfAsync(1);

        var preview = await PreviewAsync(pm, team);

        Assert.Equal(Weekdays.Select(d => new ShortDay(d, 1, 2)), preview.ShortDays);
    }

    [Fact]
    public async Task A_passed_month_one_too_far_ahead_and_an_empty_team_are_refused()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, _, _) = await factory.TeamOfAsync(1);
        var empty = await factory.CreateTeamAsync();

        foreach (var month in new[] { First.AddMonths(-2), First.AddMonths(12) })
            Assert.Equal(["month"], (await SettingsApi.ErrorsAsync(await PreviewResponseAsync(pm, team, Plan(month: month)))).Keys);
        Assert.Equal(HttpStatusCode.OK, (await PreviewResponseAsync(pm, team, Plan(month: First.AddMonths(11)))).StatusCode);
        Assert.False((await (await PreviewResponseAsync(pm, empty.Id, Plan())).ReadConflictAsync()).NeedsConfirmation);
        Assert.Equal(HttpStatusCode.BadRequest, (await PreviewResponseAsync(pm, team, Plan(mode: "Whatever"))).StatusCode);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}
