using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>
/// Someone suddenly cannot come: they are off, taken off their days, and whoever was chosen takes each day over. The caller sends
/// every day they were shown, so a day assigned in the meantime is never emptied unseen.
/// </summary>
public sealed class AddUnexpectedLeave(
    IAppDbContext db, TeamAccess access, IIdentityService identity, ISystemSettings settings, TimeProvider clock, IAuditLog audit, LeaveCover cover)
{
    public const string Stale = "The calendar changed in the meantime. Check who covers and save again.";

    public async Task<Result<LeaveSavedDto>> ExecuteAsync(Guid teamId, UnexpectedLeaveRequest request, CurrentUser caller)
    {
        await using var transaction = await db.BeginTransactionAsync();
        await db.LockTeamAsync(teamId);
        if (await access.ForAsync(teamId, caller) is not { } reach) return Result<LeaveSavedDto>.NotFound();
        if (!reach.CanManage) return Result<LeaveSavedDto>.Forbidden(TeamAccess.ViewOnly);

        var today = PhilippineTime.Today(clock);
        var errors = new ValidationErrors();
        var range = await LeaveCover.ReadAsync(new DaysOffRequest(request.UserId, request.From, request.To), teamId, today, settings, db, errors);
        if (request.Covers is null) errors.Add("covers", "Choose who covers.");
        if (errors.Any) return errors;

        var days = await cover.FindAsync(teamId, range.UserId, range.From, range.To);
        var asked = request.Covers!.ToLookup(c => c.Date, c => c.UserId);
        if (request.Covers!.Count != days.Count || days.Any(d => asked[d.Date.ToString("yyyy-MM-dd")].Count() != 1)) return Result<LeaveSavedDto>.Conflict(Stale);
        var chosen = days.Select(d => (d.Date, UserId: asked[d.Date.ToString("yyyy-MM-dd")].Single(), d.Free)).ToList();
        if (chosen.Any(c => c.UserId is not null && c.Free.All(f => f.UserId != c.UserId))) return Result<LeaveSavedDto>.Conflict(Stale);

        var recorded = await db.DaysOff.Where(d => d.UserId == range.UserId && d.Date >= range.From && d.Date <= range.To).Select(d => d.Date).ToListAsync();
        var added = range.Days.Except(recorded).ToList();
        if (added.Count == 0 && days.Count == 0) return new LeaveSavedDto(0, 0);

        var now = clock.GetUtcNow();
        var by = CalendarRules.By(caller);
        db.Assignments.RemoveRange(await db.Assignments.Where(a => a.UserId == range.UserId && a.Date >= range.From && a.Date <= range.To).ToListAsync());
        db.DaysOff.AddRange(added.Select(day => new DayOff { UserId = range.UserId, Date = day, Kind = DayOffKind.Unexpected, CreatedAt = now, CreatedBy = by }));
        var covers = chosen.Where(c => c.UserId is not null).ToList();
        db.Assignments.AddRange(covers.Select(c => new Assignment
        {
            TeamId = teamId, UserId = c.UserId!, Date = c.Date, Source = AssignmentSource.Manual, CreatedAt = now, CreatedBy = by,
        }));

        var names = CalendarRules.Names(await identity.ListUsersAsync());
        audit.Record(new AuditRecord(
            AuditAreas.Calendar, "calendar.unexpected_leave_added", $"Added unexpected leave for {names.NameOf(range.UserId)}: {range.Text}",
            "Team", teamId.ToString(), reach.Team.Name,
            new ChangeSet().Add("Covered by", null, chosen.Count == 0 ? null
                : string.Join("; ", chosen.Select(c => $"{AuditText.Day(c.Date)}: {(c.UserId is null ? "nobody" : names.NameOf(c.UserId))}"))).ToList()), caller);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception ex) when (DbErrors.IsLostRace(ex))
        {
            return Result<LeaveSavedDto>.Conflict(CalendarRules.LostRace);
        }
        await transaction.CommitAsync();
        return new LeaveSavedDto(added.Count, covers.Count);
    }
}
