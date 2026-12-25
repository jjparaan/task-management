using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>Takes back the chosen days off, planned or not. Assignments removed when they were added do not return, and whoever covered stays.</summary>
public sealed class RemoveDaysOff(IAppDbContext db, TeamAccess access, IIdentityService identity, IAuditLog audit)
{
    private const int MaxDays = 90;

    public async Task<Result<DaysOffSavedDto>> ExecuteAsync(Guid teamId, RemoveDaysOffRequest request, CurrentUser caller)
    {
        await using var transaction = await db.BeginTransactionAsync();
        await db.LockTeamAsync(teamId);
        if (await access.ForAsync(teamId, caller) is not { } reach) return Result<DaysOffSavedDto>.NotFound();
        if (!reach.CanManage) return Result<DaysOffSavedDto>.Forbidden(TeamAccess.ViewOnly);

        var errors = new ValidationErrors();
        var userId = request.UserId ?? "";
        if (!await db.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == userId)) errors.Add("userId", "Choose someone in this team.");
        var dates = new HashSet<DateOnly>();
        foreach (var text in request.Dates ?? [])
            if (PhilippineTime.TryParseDay(text, out var date)) dates.Add(date);
            else errors.Add("dates", "Choose a date.");
        if (request.Dates is not { Count: > 0 }) errors.Add("dates", "Choose at least one day.");
        else if (dates.Count > MaxDays) errors.Add("dates", $"Choose up to {MaxDays} days at a time.");
        if (errors.Any) return errors;

        var recorded = await db.DaysOff.Where(d => d.UserId == userId && dates.Contains(d.Date)).OrderBy(d => d.Date).ToListAsync();
        if (recorded.Count == 0) return new DaysOffSavedDto(0);

        db.DaysOff.RemoveRange(recorded);
        var name = CalendarRules.Names(await identity.ListUsersAsync()).NameOf(userId);
        var what = recorded.All(d => d.Kind == DayOffKind.Unexpected) ? "unexpected leave" : "days off";
        audit.Record(new AuditRecord(
            AuditAreas.Calendar, "calendar.days_off_removed", $"Removed {what} for {name}: {Text(recorded.Select(d => d.Date))}", "Team", teamId.ToString(), reach.Team.Name), caller);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new DaysOffSavedDto(recorded.Count);
    }

    /// <summary>The days in runs: "Mon, Jan 4, 2027 to Wed, Jan 6, 2027; Fri, Jan 8, 2027".</summary>
    private static string Text(IEnumerable<DateOnly> days)
    {
        var runs = new List<DaysOffRange>();
        foreach (var day in days)
            if (runs.Count > 0 && runs[^1].To.AddDays(1) == day) runs[^1] = runs[^1] with { To = day };
            else runs.Add(new DaysOffRange("", day, day));
        return string.Join("; ", runs.Select(r => r.Text));
    }
}
