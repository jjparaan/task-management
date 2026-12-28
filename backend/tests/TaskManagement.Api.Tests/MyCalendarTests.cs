using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.MyCalendar;
using TaskManagement.Application.Notifications;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.MyCalendar;
using TaskManagement.Domain.Settings;

namespace TaskManagement.Api.Tests;

/// <summary>A person's own calendar, and their reminders in the bell.</summary>
public class MyCalendarTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/my-calendar";
    private const string Entries = $"{Url}/entries";

    /// <summary>A day well inside next month, so that the week around it is in the month too.</summary>
    private static DateOnly Day => CalendarApi.NextMonth.AddDays(9);

    private static object Reminder(DateOnly date, string title = "Send report", string? time = null, int daysBefore = 0, string repeat = "None", DateOnly? until = null, string? details = null) =>
        new { kind = "Reminder", title, details, date = date.Iso(), time, daysBefore, repeat, until = until?.Iso() };

    private static object Note(DateOnly date, string title = "Idea") => new { kind = "Note", title, date = date.Iso() };

    private static async Task<MyCalendarDto> MonthAsync(HttpClient client, DateOnly month) => await (await client.GetAsync($"{Url}?month={month:yyyy-MM}")).ReadAsAsync<MyCalendarDto>();

    private static async Task<Guid> AddAsync(HttpClient client, object entry)
    {
        var response = await client.PostJsonAsync(Entries, entry);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadAsAsync<MyEntrySavedDto>()).Id;
    }

    private static async Task<List<(string, DateOnly, bool)>> BellAsync(HttpClient client) =>
        (await (await client.GetAsync("/api/notifications")).ReadAsAsync<NotificationsDto>()).Reminders.Select(r => (r.Title, r.Date, r.Read)).ToList();

    [Fact]
    public async Task The_month_shows_own_entries_beside_the_days_from_the_Scheduler()
    {
        var (client, id) = await factory.SignedInPersonAsync();
        var team = await factory.CreateTeamAsync(members: [id]);
        await factory.AssignAsync(team.Id, id, AssignmentSource.Auto, Day);
        await factory.WithDbAsync(async db =>
        {
            db.DaysOff.Add(new DayOff { UserId = id, Date = Day.AddDays(1), CreatedBy = "test" });
            await db.SaveChangesAsync();
        });
        await AddAsync(client, Note(Day));
        await AddAsync(client, Reminder(Day, time: "15:00", daysBefore: 2, details: "  To Paula "));

        var month = await MonthAsync(client, Day);

        Assert.Equal((team.Name, false), (month.Days[Day.Day - 1].TeamName, month.Days[Day.Day - 1].DayOff));
        Assert.Equal((null, true), (month.Days[Day.Day].TeamName, month.Days[Day.Day].DayOff));
        Assert.Equal([(EntryKind.Reminder, "Send report", "To Paula", "15:00", 2), (EntryKind.Note, "Idea", null, null, 0)],
            month.Entries.Select(e => (e.Kind, e.Title, e.Details, e.Time, e.DaysBefore)));
        Assert.Equal(1, month.DefaultDaysBefore);
    }

    [Fact]
    public async Task Nobody_else_sees_or_changes_an_entry_and_the_audit_log_does_not_record_it()
    {
        var (owner, _) = await factory.SignedInPersonAsync();
        var title = $"Private {Guid.NewGuid():N}";
        var id = await AddAsync(owner, Reminder(CalendarApi.Today, title));

        foreach (var role in new[] { Roles.SuperAdmin, Roles.PM, Roles.Member })
        {
            var other = await factory.ClientAsync(role);
            Assert.DoesNotContain((await MonthAsync(other, CalendarApi.Today)).Entries, e => e.Id == id);
            Assert.DoesNotContain(await BellAsync(other), r => r.Item1 == title);
            Assert.Equal(HttpStatusCode.NotFound, (await other.PutJsonAsync($"{Entries}/{id}", Reminder(Day, "Mine now"))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Entries}/{id}")).StatusCode);
            await other.PostJsonAsync("/api/notifications/reminders/read", new { entryId = id, date = CalendarApi.Today.Iso() });
        }

        Assert.Equal([(title, CalendarApi.Today, false)], await BellAsync(owner));
        Assert.Equal(HttpStatusCode.OK, (await owner.PutJsonAsync($"{Entries}/{id}", Reminder(Day, title))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"{Entries}/{id}")).StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.AuditEntries.AnyAsync(a => a.Summary.Contains(title) || a.TargetId == id.ToString())));
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task What_does_not_fit_is_refused_field_by_field()
    {
        var (client, _) = await factory.SignedInPersonAsync();
        var yesterday = CalendarApi.Today.AddDays(-1);

        async Task RefusedAsync(object entry, params string[] fields)
        {
            var response = await client.PostJsonAsync(Entries, entry);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.ReadAsAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>();
            Assert.Equal(fields.Order(), problem.Errors.Keys.Order());
        }

        await RefusedAsync(new { title = "No kind", date = Day.Iso() }, "kind");
        await RefusedAsync(Reminder(yesterday, " "), "title", "date");
        await RefusedAsync(Reminder(Day, new string('x', 121), details: new string('x', 1001)), "title", "details");
        await RefusedAsync(Reminder(Day, time: "25:00", daysBefore: 31), "time", "daysBefore");
        await RefusedAsync(Reminder(Day, repeat: "Weekly", until: Day.AddDays(-1)), "until");
        await RefusedAsync(new { kind = "Note", title = "No date" }, "date");
        await AddAsync(client, Note(yesterday)); // a note may look back
    }

    [Fact]
    public async Task A_reminder_that_has_passed_can_still_be_edited_but_not_moved_to_another_past_day()
    {
        var (client, _) = await factory.SignedInPersonAsync();
        var id = await AddAsync(client, Reminder(CalendarApi.Today));
        var past = CalendarApi.Today.AddDays(-3);
        await factory.WithDbAsync(db => db.CalendarEntries.Where(e => e.Id == id).ExecuteUpdateAsync(s => s.SetProperty(e => e.Date, past)));

        Assert.Equal(HttpStatusCode.OK, (await client.PutJsonAsync($"{Entries}/{id}", Reminder(past, "New title"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutJsonAsync($"{Entries}/{id}", Reminder(past.AddDays(1)))).StatusCode);
        Assert.Equal([("New title", past, false)], await BellAsync(client));
    }

    [Fact]
    public async Task One_date_of_a_series_can_be_deleted_and_changing_the_series_brings_no_old_gap_along()
    {
        var (client, _) = await factory.SignedInPersonAsync();
        var id = await AddAsync(client, Reminder(CalendarApi.NextMonth, repeat: "Weekly"));
        async Task<int[]> DaysAsync() => (await MonthAsync(client, Day)).Entries.Select(e => e.Date.Day).Where(d => d <= 22).ToArray();
        Assert.Equal(new[] { 1, 8, 15, 22 }, await DaysAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Entries}/{id}?date={CalendarApi.NextMonth.AddDays(7).Iso()}")).StatusCode);
        await client.DeleteAsync($"{Entries}/{id}?date={CalendarApi.NextMonth.AddDays(7).Iso()}");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync($"{Entries}/{id}?date={CalendarApi.NextMonth.AddDays(8).Iso()}")).StatusCode);
        Assert.Equal(new[] { 1, 15, 22 }, await DaysAsync());

        await client.PutJsonAsync($"{Entries}/{id}", Reminder(CalendarApi.NextMonth, "New title", repeat: "Weekly"));
        Assert.Equal(new[] { 1, 15, 22 }, await DaysAsync());
        await client.PutJsonAsync($"{Entries}/{id}", Reminder(CalendarApi.NextMonth.AddDays(1), repeat: "Weekly"));
        Assert.Equal(new[] { 2, 9, 16 }, (await DaysAsync()).Take(3));

        await client.DeleteAsync($"{Entries}/{id}");
        Assert.Empty(await DaysAsync());
    }

    [Fact]
    public async Task A_reminder_is_in_the_bell_from_that_many_days_before_until_it_is_read_and_the_hours_are_over()
    {
        var (client, _) = await factory.SignedInPersonAsync();
        var today = CalendarApi.Today;
        var id = await AddAsync(client, Reminder(today.AddDays(2), "Due", daysBefore: 2));
        await AddAsync(client, Reminder(today.AddDays(3), "Not yet", daysBefore: 2));
        await AddAsync(client, Note(today, "Never"));
        Assert.Equal([("Due", today.AddDays(2), false)], await BellAsync(client));

        await client.PostJsonAsync("/api/notifications/reminders/read", new { entryId = id, date = today.AddDays(2).Iso() });
        Assert.Equal([("Due", today.AddDays(2), true)], await BellAsync(client));
        await factory.WithDbAsync(db => db.ReminderReads.Where(r => r.EntryId == id).ExecuteUpdateAsync(s => s.SetProperty(r => r.ReadAt, DateTimeOffset.UtcNow.AddHours(-49))));
        Assert.Empty(await BellAsync(client));

        // Another title is the same reminder; another day is news.
        await client.PutJsonAsync($"{Entries}/{id}", Reminder(today.AddDays(2), "Renamed", daysBefore: 2));
        Assert.Empty(await BellAsync(client));
        await client.PutJsonAsync($"{Entries}/{id}", Reminder(today.AddDays(1), "Moved", daysBefore: 2));
        Assert.Equal([("Moved", today.AddDays(1), false)], await BellAsync(client));

        await client.PostAsync("/api/notifications/read-all", null);
        Assert.Equal([("Moved", today.AddDays(1), true)], await BellAsync(client));
    }

    [Fact]
    public async Task A_repeating_reminder_is_in_the_bell_once_and_its_next_date_is_unread()
    {
        var (client, id) = await factory.SignedInPersonAsync();
        var first = CalendarApi.Today;
        await AddAsync(client, Reminder(first, repeat: "Weekly", daysBefore: 1));
        var caller = new CurrentUser(id, null, null, [Roles.Member]);

        async Task<List<DueReminder>> OnAsync(DateOnly day, bool read = false) => await factory.WithDbAsync(async db =>
        {
            var feed = new ReminderFeed(db, new MutableClock(new DateTimeOffset(day.ToDateTime(new TimeOnly(0, 30)), TimeSpan.FromHours(8)).ToUniversalTime()));
            if (read) await feed.MarkReadAsync(await feed.DueAsync(caller));
            return await feed.DueAsync(caller);
        });

        Assert.Equal((first, true), (Assert.Single(await OnAsync(first.AddDays(5), read: true)).Date, (await OnAsync(first.AddDays(5)))[0].ReadAt is not null));
        var next = Assert.Single(await OnAsync(first.AddDays(6)));
        Assert.Equal((first.AddDays(7), null), (next.Date, next.ReadAt));
        await OnAsync(first.AddDays(13), read: true);
        Assert.Equal([first.AddDays(14)], await factory.WithDbAsync(db => db.ReminderReads.Where(r => r.EntryId == next.Entry.Id).Select(r => r.Date).ToListAsync()));
    }
}

/// <summary>Moves its own database one migration back and forth.</summary>
public class SchedulerSettingsMigrationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task The_settings_get_their_new_names_and_keep_their_values()
    {
        _ = factory.Server;
        await factory.WithDbAsync(async db =>
        {
            await db.SystemSettings.Where(s => s.Name == SettingNames.MembersPerDay).ExecuteUpdateAsync(s => s.SetProperty(x => x.Value, "4"));
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("AddMoveNotes");
            Assert.Equal("4", (await db.SystemSettings.AsNoTracking().SingleAsync(s => s.NormalizedName == "CALENDAR_MEMBERS_PER_DAY")).Value);
            await migrator.MigrateAsync();
            Assert.Equal(("scheduler_members_per_day", "4"), await db.SystemSettings.Where(s => s.NormalizedName == "SCHEDULER_MEMBERS_PER_DAY").Select(s => new ValueTuple<string, string>(s.Name, s.Value)).SingleAsync());
            Assert.False(await db.SystemSettings.AnyAsync(s => s.Name.StartsWith("calendar_")));
        });
    }
}
