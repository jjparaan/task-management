using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>A day whose names were dragged: who was on it before, and who is on it now.</summary>
internal sealed record MovedDay(DateOnly Date, HashSet<string> Before, HashSet<string> After);

/// <summary>What to store and what to delete. A plan starts it off; moves by hand change it.</summary>
internal sealed record AssignmentChanges(Dictionary<PlannedAssignment, AssignmentSource> Added, HashSet<Assignment> Removed);

/// <summary>Reads, checks and applies days whose names were dragged, on the saved calendar or on top of a plan.</summary>
internal static class MovedDays
{
    private const string Field = "days";

    /// <summary>All in one month, from today on: earlier days are corrected one at a time, on the day itself.</summary>
    public static List<MovedDay> Read(List<DayPeopleRequest>? days, DateOnly today, DateOnly lastDay, ValidationErrors errors)
    {
        var moved = new List<MovedDay>();
        foreach (var day in days ?? [])
        {
            if (!PhilippineTime.TryParseDay(day?.Date, out var date) || day!.UserIds is null || day.ExpectedUserIds is null) errors.Add(Field, "A day or its names are missing.");
            else if (date < today) errors.Add(Field, $"{AuditText.Day(date)} has passed. Open that day to correct it.");
            else if (date > lastDay) errors.Add(Field, CalendarRules.TooFar(lastDay));
            else moved.Add(new MovedDay(date, day.ExpectedUserIds.ToHashSet(), day.UserIds.ToHashSet()));
            if (errors.Any) return moved;
        }
        if (moved.Select(d => d.Date).Distinct().Count() != moved.Count) errors.Add(Field, "Send each day once.");
        else if (moved.Select(d => (d.Date.Year, d.Date.Month)).Distinct().Count() > 1) errors.Add(Field, "Move names within one month at a time.");
        return moved;
    }

    /// <summary>Changes <paramref name="changes"/> to what the caller left on each day. False when a day no longer has the names they started from.</summary>
    public static async Task<bool> ApplyAsync(
        IAppDbContext db, Guid teamId, List<MovedDay> days, AssignmentChanges changes, IReadOnlyList<UserAccount> accounts, ValidationErrors errors)
    {
        if (days.Count == 0) return true;
        var dates = days.Select(d => d.Date).ToList();
        var stored = (await db.Assignments.Where(a => a.TeamId == teamId && dates.Contains(a.Date)).ToListAsync()).ToLookup(a => a.Date);
        var byHand = new List<PlannedAssignment>();
        foreach (var day in days)
        {
            var there = stored[day.Date].Except(changes.Removed).Select(a => a.UserId)
                .Concat(changes.Added.Keys.Where(a => a.Date == day.Date).Select(a => a.UserId)).ToHashSet();
            if (!there.SetEquals(day.Before)) return false;

            foreach (var userId in there.Except(day.After))
                if (!changes.Added.Remove(new PlannedAssignment(userId, day.Date)))
                    changes.Removed.Add(stored[day.Date].Single(a => a.UserId == userId));
            foreach (var userId in day.After.Except(there).Order(StringComparer.Ordinal))
            {
                var assignment = new PlannedAssignment(userId, day.Date);
                byHand.Add(assignment);
                // The plan took them off this day and the caller put them back: the row stays.
                if (stored[day.Date].FirstOrDefault(a => a.UserId == userId) is { } back)
                {
                    changes.Removed.Remove(back);
                    back.Source = AssignmentSource.Manual;
                }
                else changes.Added[assignment] = AssignmentSource.Manual;
            }
        }
        await CheckFreeAsync(db, teamId, byHand, accounts, errors, Field, on => $"on {AuditText.Day(on)}");
        return true;
    }

    public static void Store(this IAppDbContext db, AssignmentChanges changes, Guid teamId, CurrentUser caller, TimeProvider clock)
    {
        db.Assignments.RemoveRange(changes.Removed);
        db.Assignments.AddRange(changes.Added.Select(added => new Assignment
        {
            TeamId = teamId, UserId = added.Key.UserId, Date = added.Key.Date, Source = added.Value, CreatedAt = clock.GetUtcNow(), CreatedBy = CalendarRules.By(caller),
        }));
    }

    /// <summary>One line per day for the audit log: the names before and after.</summary>
    public static ChangeSet AddTo(this List<MovedDay> days, ChangeSet changes, IReadOnlyDictionary<string, string> names)
    {
        foreach (var day in days.OrderBy(d => d.Date)) changes.Add(AuditText.Day(day.Date), names.Line(day.Before), names.Line(day.After));
        return changes;
    }

    /// <summary>
    /// Refuses people who cannot be put on a day: not an active member, off, or already assigned in another team. Only people being
    /// added are checked: someone already there may stay although they have since left the team.
    /// </summary>
    /// <param name="when">How a message names the day.</param>
    public static async Task CheckFreeAsync(
        IAppDbContext db, Guid teamId, IReadOnlyCollection<PlannedAssignment> added, IReadOnlyList<UserAccount> accounts, ValidationErrors errors, string field,
        Func<DateOnly, string> when)
    {
        var (ids, dates) = (added.Select(a => a.UserId).Distinct().ToList(), added.Select(a => a.Date).Distinct().ToList());
        var members = await db.TeamMembers.Where(m => m.TeamId == teamId && ids.Contains(m.UserId)).Select(m => m.UserId).ToListAsync();
        var off = (await db.DaysOff.Where(d => dates.Contains(d.Date) && ids.Contains(d.UserId)).Select(d => new { d.UserId, d.Date }).ToListAsync())
            .Select(d => new PlannedAssignment(d.UserId, d.Date)).ToHashSet();
        var elsewhere = (await db.Assignments.Where(a => a.TeamId != teamId && dates.Contains(a.Date) && ids.Contains(a.UserId)).Select(a => new { a.UserId, a.Date }).ToListAsync())
            .Select(a => new PlannedAssignment(a.UserId, a.Date)).ToHashSet();
        var names = CalendarRules.Names(accounts);
        foreach (var assignment in added)
        {
            var (userId, day) = assignment;
            if (!members.Contains(userId) || !accounts.Any(a => a.Id == userId && a.IsActive))
                errors.Add(field, names.TryGetValue(userId, out var name) && members.Contains(userId)
                    ? $"{name}'s account is not active."
                    : "Someone chosen is not in this team. Refresh the page and choose again.");
            else if (off.Contains(assignment)) errors.Add(field, $"{names.NameOf(userId)} is off {when(day)}.");
            else if (elsewhere.Contains(assignment)) errors.Add(field, $"{names.NameOf(userId)} was assigned {when(day)} in another team.");
        }
    }
}
