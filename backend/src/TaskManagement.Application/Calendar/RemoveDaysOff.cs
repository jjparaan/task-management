using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>Takes back days off, planned or not. Assignments removed when they were added do not return, and whoever covered stays.</summary>
public sealed class RemoveDaysOff(
    IAppDbContext db, TeamAccess access, IIdentityService identity, ISystemSettings settings, TimeProvider clock, IAuditLog audit)
{
    public async Task<Result<DaysOffSavedDto>> ExecuteAsync(Guid teamId, DaysOffRequest request, CurrentUser caller)
    {
        await using var transaction = await db.BeginTransactionAsync();
        await db.LockTeamAsync(teamId);
        if (await access.ForAsync(teamId, caller) is not { } reach) return Result<DaysOffSavedDto>.NotFound();
        if (!reach.CanManage) return Result<DaysOffSavedDto>.Forbidden(TeamAccess.ViewOnly);

        var errors = new ValidationErrors();
        var range = await DaysOffRange.ReadAsync(request, teamId, CalendarRules.LastDay(PhilippineTime.Today(clock), settings), db, errors);
        if (errors.Any) return errors;

        var recorded = await db.DaysOff.Where(d => d.UserId == range.UserId && d.Date >= range.From && d.Date <= range.To).ToListAsync();
        if (recorded.Count == 0) return new DaysOffSavedDto(0);

        db.DaysOff.RemoveRange(recorded);
        var name = CalendarRules.Names(await identity.ListUsersAsync()).NameOf(range.UserId);
        var what = recorded.All(d => d.Kind == DayOffKind.Unexpected) ? "unexpected leave" : "days off";
        audit.Record(new AuditRecord(
            AuditAreas.Calendar, "calendar.days_off_removed", $"Removed {what} for {name}: {range.Text}", "Team", teamId.ToString(), reach.Team.Name), caller);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new DaysOffSavedDto(recorded.Count);
    }
}
