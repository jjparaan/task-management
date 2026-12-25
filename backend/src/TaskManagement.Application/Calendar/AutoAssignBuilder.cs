using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.Settings;

namespace TaskManagement.Application.Calendar;

/// <summary>A worked-out plan against what is stored now: only the real differences.</summary>
internal sealed record BuiltPlan(
    DateOnly Month, List<PlannedAssignment> Added, List<Assignment> Removed, IReadOnlyList<ShortDay> ShortDays, List<PlanTotalDto> Totals,
    IReadOnlyList<UserAccount> Accounts, Dictionary<string, string> Names, string Fingerprint);

/// <summary>
/// Loads a team's month and has the planner share it out. The preview and the save both come through here, so what is saved is
/// worked out exactly like what was shown.
/// </summary>
public sealed class AutoAssignBuilder(IAppDbContext db, IIdentityService identity, ISystemSettings settings, TimeProvider clock)
{
    internal async Task<Result<BuiltPlan>> BuildAsync(Guid teamId, AutoAssignRequest request)
    {
        var errors = new ValidationErrors();
        var today = PhilippineTime.Today(clock);
        if (!CalendarRules.TryMonth(request.Month, errors, out var first)) return errors;
        var last = first.AddMonths(1).AddDays(-1);
        if (last <= today) return errors.Add("month", "This month has no days left to plan.");
        var lastDay = CalendarRules.LastDay(today, settings);
        if (first > lastDay) return errors.Add("month", $"Choose a month up to {lastDay:MMMM yyyy}.");

        var accounts = await identity.ListUsersAsync();
        var active = accounts.Where(a => a.IsActive).Select(a => a.Id).ToHashSet();
        var members = (await db.TeamMembers.AsNoTracking().Where(m => m.TeamId == teamId).ToListAsync()).Where(m => active.Contains(m.UserId)).ToList();
        if (members.Count == 0) return Result<BuiltPlan>.Conflict("This team has no active members to assign.");
        var ids = members.Select(m => m.UserId).ToList();

        // Earlier months decide who gets an extra day, whichever team those days were in.
        var since = first.AddMonths(-settings.GetInt(SettingNames.FairnessMonths));
        var holidays = (await db.Holidays.Where(h => h.Date >= since && h.Date <= last).Select(h => h.Date).ToListAsync()).ToHashSet();
        var recent = (await db.Assignments.AsNoTracking().Where(a => ids.Contains(a.UserId) && a.Date >= since && a.Date < first)
            .Select(a => new { a.UserId, a.Date }).ToListAsync()).ToLookup(a => a.UserId, a => a.Date);

        // A day someone already has in another team is as closed to this one as a day off.
        var closed = (await db.DaysOff.Where(d => ids.Contains(d.UserId) && d.Date >= first && d.Date <= last).Select(d => new { d.UserId, d.Date })
                .Union(db.Assignments.Where(a => a.TeamId != teamId && ids.Contains(a.UserId) && a.Date >= first && a.Date <= last).Select(a => new { a.UserId, a.Date }))
                .ToListAsync()).ToLookup(d => d.UserId, d => d.Date);

        var stored = await db.Assignments.Where(a => a.TeamId == teamId && a.Date >= first && a.Date <= last).ToListAsync();
        var takenBack = request.Mode == AutoAssignMode.StartOver
            ? stored.Where(a => a.Source == AssignmentSource.Auto && a.Date > today).ToList()
            : [];
        var plan = AutoAssignPlanner.Plan(new PlannerInput(
            first, today, settings.GetInt(SettingNames.MembersPerDay), request.IncludeWeekends, request.IncludeHolidays,
            settings.GetInt(SettingNames.LeaveLowersShare) == 1, holidays,
            members.Select(m => new PlannerMember(
                m.UserId, m.JoinedOn, closed[m.UserId].ToHashSet(), recent[m.UserId].Count(),
                recent[m.UserId].Count(d => AutoAssignPlanner.IsSpecial(d, holidays)))).ToList(),
            stored.Except(takenBack).Select(a => new PlannedAssignment(a.UserId, a.Date)).ToList()));

        // Starting over often gives a person the same day back: that is no change.
        var planned = plan.Added.ToHashSet();
        var removed = takenBack.Where(a => !planned.Contains(new PlannedAssignment(a.UserId, a.Date))).OrderBy(a => a.Date).ToList();
        var had = takenBack.Select(a => new PlannedAssignment(a.UserId, a.Date)).ToHashSet();
        var added = plan.Added.Where(a => !had.Contains(a)).ToList();

        var names = CalendarRules.Names(accounts);
        var totals = plan.Totals.Select(t => new PlanTotalDto(t.UserId, names.NameOf(t.UserId), stored.Count(a => a.UserId == t.UserId), t.Days, t.SpecialDays))
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.UserId, StringComparer.Ordinal).ToList();
        return new BuiltPlan(first, added, removed, plan.ShortDays, totals, accounts, names, FingerprintOf(added, removed));
    }

    /// <summary>The same changes always give the same text, whatever order they were worked out in.</summary>
    private static string FingerprintOf(IEnumerable<PlannedAssignment> added, IEnumerable<Assignment> removed)
    {
        var lines = added.Select(a => $"+{a.Date:yyyy-MM-dd}|{a.UserId}").Concat(removed.Select(a => $"-{a.Date:yyyy-MM-dd}|{a.UserId}")).Order(StringComparer.Ordinal);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines))));
    }
}
