using System.Globalization;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>
/// Saves the days between which names were dragged, all or none. The caller sends the names each day started with, so a change
/// someone else made in the meantime is never overwritten unseen.
/// </summary>
public sealed class MovePeople(
    IAppDbContext db, TeamAccess access, IIdentityService identity, ISystemSettings settings, TimeProvider clock, IAuditLog audit)
{
    public const string Stale = "Someone else changed this calendar. Check your moves and save again.";

    public async Task<Result<bool>> ExecuteAsync(Guid teamId, MovePeopleRequest request, CurrentUser caller)
    {
        await using var transaction = await db.BeginTransactionAsync();
        await db.LockTeamAsync(teamId);
        if (await access.ForAsync(teamId, caller) is not { } reach) return Result<bool>.NotFound();
        if (!reach.CanManage) return Result<bool>.Forbidden(TeamAccess.ViewOnly);

        var errors = new ValidationErrors();
        var today = PhilippineTime.Today(clock);
        var days = MovedDays.Read(request.Days, today, CalendarRules.LastDay(today, settings), errors);
        if (errors.Any) return errors;

        var accounts = await identity.ListUsersAsync();
        var names = CalendarRules.Names(accounts);
        var notes = MoveNotes.Read(request.Notes, days, today, names, errors);
        if (errors.Any) return errors;
        var changes = new AssignmentChanges([], []);
        if (!await MovedDays.ApplyAsync(db, teamId, days, changes, accounts, errors)) return Result<bool>.Conflict(Stale);
        if (errors.Any) return errors;
        if (changes.Added.Count == 0 && changes.Removed.Count == 0) return true;

        db.Store(changes, teamId, caller, clock);
        db.Store(notes, teamId, caller, clock);
        audit.Record(new AuditRecord(
            AuditAreas.Calendar, "calendar.people_moved",
            $"Moved people in {days[0].Date.ToString("MMMM yyyy", CultureInfo.InvariantCulture)} for {reach.Team.Name}", "Team", teamId.ToString(), reach.Team.Name,
            notes.AddTo(days.AddTo(new ChangeSet(), names), names).ToList()), caller);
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
}
