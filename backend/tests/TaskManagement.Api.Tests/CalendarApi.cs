using System.Net;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Calendar;
using TaskManagement.Application.Common;
using TaskManagement.Application.Teams;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Api.Tests;

/// <summary>Arranges teams and reads the calendar for the calendar tests.</summary>
internal static class CalendarApi
{
    public static DateOnly Today => PhilippineTime.Today(TimeProvider.System);

    /// <summary>The first day of next month: a whole month that is still ahead, whatever day the tests run.</summary>
    public static DateOnly NextMonth => new DateOnly(Today.Year, Today.Month, 1).AddMonths(1);

    public static string Iso(this DateOnly day) => day.ToString("yyyy-MM-dd");

    public static async Task<TeamDto> CreateTeamAsync(this ApiFactory factory, string[]? leads = null, string[]? members = null)
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var response = await pm.PostJsonAsync("/api/admin/teams",
            new { name = $"Team {Guid.NewGuid().ToString("N")[..10]}", leadIds = leads ?? [], memberIds = members ?? [] });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsAsync<TeamDto>();
    }

    /// <summary>A team with this many members; returns their ids too.</summary>
    public static async Task<(Guid Id, string Name, List<(string Id, string Name)> People)> TeamOfAsync(this ApiFactory factory, int size)
    {
        var people = new List<(string Id, string Name)>();
        for (var i = 0; i < size; i++) people.Add(await factory.CreatePersonAsync());
        var team = await factory.CreateTeamAsync(members: people.Select(p => p.Id).ToArray());
        return (team.Id, team.Name, people);
    }

    public static async Task<CalendarDto> CalendarAsync(this HttpClient client, Guid teamId, DateOnly month) =>
        await (await client.GetAsync($"/api/calendar/{teamId}?month={month:yyyy-MM}")).ReadAsAsync<CalendarDto>();

    public static Task<HttpResponseMessage> SetDayAsync(this HttpClient client, Guid teamId, DateOnly day, string[] people, string[]? expected = null) =>
        client.PutJsonAsync($"/api/calendar/{teamId}/days/{day.Iso()}", new { userIds = people, expectedUserIds = expected ?? [] });

    public static Task AssignAsync(this ApiFactory factory, Guid teamId, string userId, AssignmentSource source, params DateOnly[] days) =>
        factory.WithDbAsync(async db =>
        {
            db.Assignments.AddRange(days.Select(day => new Assignment
            {
                TeamId = teamId, UserId = userId, Date = day, Source = source, CreatedAt = DateTimeOffset.UtcNow, CreatedBy = "test",
            }));
            await db.SaveChangesAsync();
        });

    /// <summary>A team's stored assignments in date order.</summary>
    public static Task<List<Assignment>> StoredAsync(this ApiFactory factory, Guid teamId) =>
        factory.WithDbAsync(db => db.Assignments.AsNoTracking().Where(a => a.TeamId == teamId).OrderBy(a => a.Date).ThenBy(a => a.UserId).ToListAsync());

    /// <summary>What the calendar recorded about a team, oldest first.</summary>
    public static Task<List<Domain.Audit.AuditEntry>> CalendarEntriesAsync(this ApiFactory factory, Guid teamId) =>
        factory.WithDbAsync(db => db.AuditEntries.AsNoTracking().Where(a => a.TargetId == teamId.ToString() && a.Area == "Calendar").OrderBy(a => a.At).ToListAsync());
}
