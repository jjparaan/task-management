using System.Globalization;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>
/// Saves a plan that was previewed. The plan is worked out again under the team lock; if anything changed what it would do since
/// the preview, nothing is saved and the caller is asked to look again. Names dragged on the plan are saved with it.
/// </summary>
public sealed class AutoAssign(IAppDbContext db, TeamAccess access, AutoAssignBuilder builder, TimeProvider clock, IAuditLog audit)
{
    public const string Stale = "The schedule changed. Check the new plan.";

    public async Task<Result<AutoAssignSavedDto>> ExecuteAsync(Guid teamId, AutoAssignRequest request, CurrentUser caller)
    {
        await using var transaction = await db.BeginTransactionAsync();
        await db.LockTeamAsync(teamId);
        if (await access.ForAsync(teamId, caller) is not { } reach) return Result<AutoAssignSavedDto>.NotFound();
        if (!reach.CanManage) return Result<AutoAssignSavedDto>.Forbidden(TeamAccess.ViewOnly);
        if (string.IsNullOrWhiteSpace(request.Fingerprint)) return new ValidationErrors().Add("fingerprint", "Preview the plan first.");

        var built = await builder.BuildAsync(teamId, request);
        if (!built.IsSuccess) return built.As<AutoAssignSavedDto>();
        var plan = built.Value;
        if (plan.Fingerprint != request.Fingerprint) return Result<AutoAssignSavedDto>.Conflict(Stale);

        var errors = new ValidationErrors();
        var today = PhilippineTime.Today(clock);
        var moves = MovedDays.Read(request.Moves, today, plan.Month.AddMonths(1).AddDays(-1), errors);
        if (!errors.Any && moves.Any(m => m.Date < plan.Month)) errors.Add("days", "Move names within the month of the plan.");
        if (errors.Any) return errors;
        var notes = MoveNotes.Read(request.Notes, moves, today, plan.Names, errors);
        if (errors.Any) return errors;
        var assignments = new AssignmentChanges(plan.Added.ToDictionary(a => a, _ => AssignmentSource.Auto), plan.Removed.ToHashSet());
        if (!await MovedDays.ApplyAsync(db, teamId, moves, assignments, plan.Accounts, errors)) return Result<AutoAssignSavedDto>.Conflict(Stale);
        if (errors.Any) return errors;
        if (assignments.Added.Count == 0 && assignments.Removed.Count == 0) return new AutoAssignSavedDto(0, 0);
        db.Store(assignments, teamId, caller, clock);
        db.Store(notes, teamId, caller, clock);

        var changes = new ChangeSet()
            .Add("Mode", null, request.Mode == AutoAssignMode.StartOver ? "Redo auto-assigned days" : "Fill empty places")
            .Add("Include weekends", null, request.IncludeWeekends)
            .Add("Include holidays", null, request.IncludeHolidays)
            .Add("Days filled", null, plan.Added.Select(a => a.Date).Distinct().Count());
        foreach (var total in plan.Totals) changes.Add(total.Name, total.DaysBefore, total.Days);
        notes.AddTo(moves.AddTo(changes, plan.Names), plan.Names);
        audit.Record(new AuditRecord(
            AuditAreas.Calendar, "calendar.auto_assigned",
            $"Auto-assigned {plan.Month.ToString("MMMM yyyy", CultureInfo.InvariantCulture)} for {reach.Team.Name}", "Team", teamId.ToString(), reach.Team.Name,
            changes.ToList()), caller);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception ex) when (DbErrors.IsLostRace(ex))
        {
            return Result<AutoAssignSavedDto>.Conflict(CalendarRules.LostRace);
        }
        await transaction.CommitAsync();
        return new AutoAssignSavedDto(assignments.Added.Count, assignments.Removed.Count);
    }
}
