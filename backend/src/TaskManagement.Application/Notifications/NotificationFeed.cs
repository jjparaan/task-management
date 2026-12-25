using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Calendar;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Notifications;
using TaskManagement.Domain.Settings;

namespace TaskManagement.Application.Notifications;

/// <summary>A team's month, by its first day, in which nobody is assigned.</summary>
public sealed record EmptyMonth(Guid TeamId, string TeamName, DateOnly Month);

/// <summary>What the bell is made of, shared by the list and the two read calls.</summary>
public sealed class NotificationFeed(IAppDbContext db, TeamAccess access, ISystemSettings settings, TimeProvider clock)
{
    /// <summary>The teams the caller may change that have members: nobody else can do anything about an empty month.</summary>
    public async Task<List<TeamReach>> TeamsAsync(CurrentUser caller)
    {
        var managed = (await access.AllAsync(caller)).Where(t => t.CanManage).ToList();
        var staffed = await db.TeamMembers.Select(m => m.TeamId).Distinct().ToListAsync();
        return managed.Where(t => staffed.Contains(t.Team.Id)).ToList();
    }

    /// <summary>
    /// The empty months of <paramref name="teams"/>, soonest first: this month, and each later one that starts within
    /// <c>notification_empty_month_days</c> days and can already be planned.
    /// </summary>
    public async Task<List<EmptyMonth>> LiveAsync(IReadOnlyList<TeamReach> teams)
    {
        var today = PhilippineTime.Today(clock);
        var first = new DateOnly(today.Year, today.Month, 1);
        var horizon = today.AddDays(settings.GetInt(SettingNames.EmptyMonthDays));
        var lastDay = CalendarRules.LastDay(today, settings);
        var months = new List<DateOnly>();
        for (var month = first; month <= horizon && month <= lastDay; month = month.AddMonths(1)) months.Add(month);

        var ids = teams.Select(t => t.Team.Id).ToList();
        var end = months[^1].AddMonths(1);
        var used = (await db.Assignments.Where(a => ids.Contains(a.TeamId) && a.Date >= first && a.Date < end)
                .Select(a => new { a.TeamId, a.Date.Year, a.Date.Month }).Distinct().ToListAsync())
            .Select(a => (a.TeamId, new DateOnly(a.Year, a.Month, 1))).ToHashSet();
        return months.SelectMany(month => teams.Where(t => !used.Contains((t.Team.Id, month))).Select(t => new EmptyMonth(t.Team.Id, t.Team.Name, month))).ToList();
    }

    public async Task<Dictionary<(Guid TeamId, DateOnly Month), DateTimeOffset>> ReadsAsync(CurrentUser caller) =>
        await db.NotificationReads.AsNoTracking().Where(r => r.UserId == caller.Id).ToDictionaryAsync(r => (r.TeamId, r.Month), r => r.ReadAt);

    /// <summary>Drops everyone's records of these teams' months that are not listed any more.</summary>
    public async Task ForgetClearedAsync(IReadOnlyList<TeamReach> teams, IReadOnlyList<EmptyMonth> live)
    {
        var ids = teams.Select(t => t.Team.Id).ToList();
        var recorded = await db.NotificationReads.Where(r => ids.Contains(r.TeamId)).Select(r => new { r.TeamId, r.Month }).Distinct().ToListAsync();
        foreach (var gone in recorded.Where(r => !live.Any(l => l.TeamId == r.TeamId && l.Month == r.Month)))
            await db.NotificationReads.Where(r => r.TeamId == gone.TeamId && r.Month == gone.Month).ExecuteDeleteAsync();
    }

    /// <summary>Records those of <paramref name="months"/> the caller has not read yet; the first time they were read stands.</summary>
    public async Task MarkReadAsync(CurrentUser caller, IEnumerable<EmptyMonth> months)
    {
        var read = await ReadsAsync(caller);
        foreach (var month in months.Where(m => !read.ContainsKey((m.TeamId, m.Month))))
        {
            db.NotificationReads.Add(new NotificationRead { UserId = caller.Id!, TeamId = month.TeamId, Month = month.Month, ReadAt = clock.GetUtcNow() });
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                db.ChangeTracker.Clear(); // a second tab was first: it is read already
            }
        }
    }
}
