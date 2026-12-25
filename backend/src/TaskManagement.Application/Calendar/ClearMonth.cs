using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;

namespace TaskManagement.Application.Calendar;

/// <summary>
/// Takes everyone off a team's days after today in one month, those set by hand too. Today and earlier are history and stay, and so
/// do days off and holidays. The caller says how many assignments they were shown; if that is no longer right, nothing is removed.
/// </summary>
public sealed class ClearMonth(IAppDbContext db, TeamAccess access, IIdentityService identity, TimeProvider clock, IAuditLog audit)
{
    public const string Stale = "The calendar changed. Check the new number.";

    public async Task<Result<MonthClearedDto>> ExecuteAsync(Guid teamId, ClearMonthRequest request, CurrentUser caller)
    {
        await using var transaction = await db.BeginTransactionAsync();
        await db.LockTeamAsync(teamId);
        if (await access.ForAsync(teamId, caller) is not { } reach) return Result<MonthClearedDto>.NotFound();
        if (!reach.CanManage) return Result<MonthClearedDto>.Forbidden(TeamAccess.ViewOnly);

        var errors = new ValidationErrors();
        if (request.Expected is null) errors.Add("expected", "Say how many assignments to remove.");
        if (!CalendarRules.TryMonth(request.Month, errors, out var first) || errors.Any) return errors;

        var today = PhilippineTime.Today(clock);
        var next = first.AddMonths(1);
        var removed = await db.Assignments.Where(a => a.TeamId == teamId && a.Date >= first && a.Date < next && a.Date > today).ToListAsync();
        if (removed.Count != request.Expected) return Result<MonthClearedDto>.Conflict(Stale);
        if (removed.Count == 0) return new MonthClearedDto(0);

        db.Assignments.RemoveRange(removed);
        var names = CalendarRules.Names(await identity.ListUsersAsync());
        audit.Record(new AuditRecord(
            AuditAreas.Calendar, "calendar.month_cleared",
            $"Cleared {first.ToString("MMMM yyyy", CultureInfo.InvariantCulture)} for {reach.Team.Name}", "Team", teamId.ToString(), reach.Team.Name,
            new ChangeSet().Add("Assignments removed", null, FutureAssignments.Describe(removed, names.NameOf)).ToList()), caller);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception ex) when (DbErrors.IsLostRace(ex))
        {
            return Result<MonthClearedDto>.Conflict(CalendarRules.LostRace);
        }
        await transaction.CommitAsync();
        return new MonthClearedDto(removed.Count);
    }
}
