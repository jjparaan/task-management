using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>
/// Sets who is on one day, by hand. Past days can be corrected too. The caller sends the names they started from, so a change
/// someone else made in the meantime is never overwritten unseen.
/// </summary>
public sealed class UpdateCalendarDay(
    IAppDbContext db, TeamAccess access, IIdentityService identity, ISystemSettings settings, TimeProvider clock, IAuditLog audit)
{
    public const string Stale = "Someone else changed this day. Check the names and save again.";

    public async Task<Result<bool>> ExecuteAsync(Guid teamId, string date, UpdateCalendarDayRequest request, CurrentUser caller)
    {
        await using var transaction = await db.BeginTransactionAsync();
        await db.LockTeamAsync(teamId);
        if (await access.ForAsync(teamId, caller) is not { } reach) return Result<bool>.NotFound();
        if (!reach.CanManage) return Result<bool>.Forbidden(TeamAccess.ViewOnly);

        var errors = new ValidationErrors();
        var lastDay = CalendarRules.LastDay(PhilippineTime.Today(clock), settings);
        if (!PhilippineTime.TryParseDay(date, out var day) || day.Year < UsualHolidays.MinYear) errors.Add("date", "Choose a date.");
        else if (day > lastDay) errors.Add("date", CalendarRules.TooFar(lastDay));
        if (request.UserIds is null) errors.Add("userIds", "Choose who is available.");
        if (request.ExpectedUserIds is null) errors.Add("expectedUserIds", "The names the day had are missing.");
        if (errors.Any) return errors;

        var current = await db.Assignments.Where(a => a.TeamId == teamId && a.Date == day).ToListAsync();
        var before = current.Select(a => a.UserId).ToHashSet();
        if (!before.SetEquals(request.ExpectedUserIds!)) return Result<bool>.Conflict(Stale);

        var wanted = request.UserIds!.ToHashSet();
        var added = wanted.Except(before).Order(StringComparer.Ordinal).ToList();
        var accounts = await identity.ListUsersAsync();
        var names = CalendarRules.Names(accounts);
        await CheckAsync(teamId, day, added, accounts, names, errors);
        if (errors.Any) return errors;
        if (wanted.SetEquals(before)) return true;

        db.Assignments.RemoveRange(current.Where(a => !wanted.Contains(a.UserId)));
        db.Assignments.AddRange(added.Select(userId => new Assignment
        {
            TeamId = teamId, UserId = userId, Date = day, Source = AssignmentSource.Manual, CreatedAt = clock.GetUtcNow(), CreatedBy = CalendarRules.By(caller),
        }));
        audit.Record(new AuditRecord(
            AuditAreas.Calendar, "calendar.day_changed", $"Changed {reach.Team.Name} on {AuditText.Day(day)}", "Team", teamId.ToString(), reach.Team.Name,
            new ChangeSet().Add("Available", names.Line(before), names.Line(wanted)).ToList()), caller);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception ex) when (DbErrors.IsLostRace(ex))
        {
            return Result<bool>.Conflict(CalendarRules.LostRace);
        }
        await transaction.CommitAsync();
        return true;
    }

    /// <summary>Only people being added are checked: someone already there may stay although they have since left the team.</summary>
    private async Task CheckAsync(
        Guid teamId, DateOnly day, List<string> added, IReadOnlyList<UserAccount> accounts, Dictionary<string, string> names, ValidationErrors errors)
    {
        var members = await db.TeamMembers.Where(m => m.TeamId == teamId && added.Contains(m.UserId)).Select(m => m.UserId).ToListAsync();
        var off = await db.DaysOff.Where(d => d.Date == day && added.Contains(d.UserId)).Select(d => d.UserId).ToListAsync();
        var elsewhere = await db.Assignments.Where(a => a.Date == day && a.TeamId != teamId && added.Contains(a.UserId)).Select(a => a.UserId).ToListAsync();
        foreach (var userId in added)
        {
            if (!members.Contains(userId) || !accounts.Any(a => a.Id == userId && a.IsActive))
                errors.Add("userIds", names.TryGetValue(userId, out var name) && members.Contains(userId)
                    ? $"{name}'s account is not active."
                    : "Someone chosen is not in this team. Refresh the page and choose again.");
            else if (off.Contains(userId)) errors.Add("userIds", $"{names.NameOf(userId)} is off that day.");
            else if (elsewhere.Contains(userId)) errors.Add("userIds", $"{names.NameOf(userId)} was assigned that day in another team.");
        }
    }
}
