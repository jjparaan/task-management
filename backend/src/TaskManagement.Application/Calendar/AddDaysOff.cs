using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>
/// Records days a member cannot be assigned. If they are already on some of those days (today or later), it asks first and then
/// takes them off. Assignments before today are history and stay.
/// </summary>
public sealed class AddDaysOff(
    IAppDbContext db, TeamAccess access, IIdentityService identity, ISystemSettings settings, TimeProvider clock, IAuditLog audit)
{
    public async Task<Result<DaysOffSavedDto>> ExecuteAsync(Guid teamId, DaysOffRequest request, CurrentUser caller)
    {
        await using var transaction = await db.BeginTransactionAsync();
        await db.LockTeamAsync(teamId);
        if (await access.ForAsync(teamId, caller) is not { } reach) return Result<DaysOffSavedDto>.NotFound();
        if (!reach.CanManage) return Result<DaysOffSavedDto>.Forbidden(TeamAccess.ViewOnly);

        var today = PhilippineTime.Today(clock);
        var errors = new ValidationErrors();
        var range = await DaysOffRange.ReadAsync(request, teamId, CalendarRules.LastDay(today, settings), db, errors);
        if (errors.Any) return errors;

        var booked = await db.Assignments
            .Where(a => a.UserId == range.UserId && a.Date >= range.From && a.Date <= range.To && a.Date >= today).OrderBy(a => a.Date).ToListAsync();
        if (booked.Count > 0 && !request.Confirm) return FutureAssignments.Confirmation<DaysOffSavedDto>(booked);

        var recorded = await db.DaysOff.Where(d => d.UserId == range.UserId && d.Date >= range.From && d.Date <= range.To).Select(d => d.Date).ToListAsync();
        var added = range.Days.Except(recorded).ToList();
        if (added.Count == 0 && booked.Count == 0) return new DaysOffSavedDto(0);

        db.Assignments.RemoveRange(booked);
        db.DaysOff.AddRange(added.Select(day => new DayOff { UserId = range.UserId, Date = day, CreatedAt = clock.GetUtcNow(), CreatedBy = CalendarRules.By(caller) }));
        var name = CalendarRules.Names(await identity.ListUsersAsync()).NameOf(range.UserId);
        audit.Record(new AuditRecord(
            AuditAreas.Calendar, "calendar.days_off_added", $"Added days off for {name}: {range.Text}", "Team", teamId.ToString(), reach.Team.Name,
            new ChangeSet().Add("Assignments removed", null, booked.Count == 0 ? null : string.Join(", ", booked.Select(a => AuditText.Day(a.Date)))).ToList()), caller);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception ex) when (DbErrors.IsLostRace(ex))
        {
            return Result<DaysOffSavedDto>.Conflict(CalendarRules.LostRace);
        }
        await transaction.CommitAsync();
        return new DaysOffSavedDto(added.Count);
    }
}
