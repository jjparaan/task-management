using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.Settings;

namespace TaskManagement.Application.Calendar;

/// <summary>One team's month: who is on each day, the holidays, and everyone's totals. Days off and notes only for those who can manage.</summary>
public sealed class GetCalendar(IAppDbContext db, TeamAccess access, IIdentityService identity, ISystemSettings settings, TimeProvider clock)
{
    public async Task<Result<CalendarDto>> ExecuteAsync(Guid teamId, string? month, CurrentUser caller)
    {
        if (await access.ForAsync(teamId, caller) is not { } reach) return Result<CalendarDto>.NotFound();

        var today = PhilippineTime.Today(clock);
        var errors = new ValidationErrors();
        if (!CalendarRules.TryMonth(month ?? PhilippineTime.MonthText(today), errors, out var first)) return errors;
        var last = first.AddMonths(1).AddDays(-1);

        var accounts = await identity.ListUsersAsync();
        var names = CalendarRules.Names(accounts);
        var active = accounts.Where(a => a.IsActive).Select(a => a.Id).ToHashSet();
        var memberIds = await db.TeamMembers.Where(m => m.TeamId == teamId).Select(m => m.UserId).ToListAsync();
        var assignments = await db.Assignments.AsNoTracking().Where(a => a.TeamId == teamId && a.Date >= first && a.Date <= last).ToListAsync();
        var holidays = await db.Holidays.AsNoTracking().Where(h => h.Date >= first && h.Date <= last).ToDictionaryAsync(h => h.Date, h => h.Name);
        var daysOff = reach.CanManage
            ? (await db.DaysOff.AsNoTracking().Where(d => memberIds.Contains(d.UserId) && d.Date >= first && d.Date <= last).ToListAsync())
                .ToLookup(d => d.Date)
            : null;

        // Both days of a move are in one month.
        var notes = reach.CanManage
            ? (await db.MoveNotes.AsNoTracking().Where(n => n.TeamId == teamId && n.From >= first && n.From <= last).OrderBy(n => n.CreatedAt).ToListAsync())
                .Select(n => new MoveNoteDto(
                    n.Id, n.UserId, names.NameOf(n.UserId), n.From, n.To, n.SwapUserId, n.SwapUserId is { } other ? names.NameOf(other) : null, n.Reason, n.CreatedBy, n.CreatedAt)).ToList()
            : null;

        var byDay = assignments.ToLookup(a => a.Date);
        var holidayDates = holidays.Keys.ToHashSet();
        var days = Enumerable.Range(0, last.Day).Select(first.AddDays).Select(day => new CalendarDayDto(
            day, AutoAssignPlanner.IsWeekend(day), holidays.GetValueOrDefault(day),
            byDay[day].Select(a => new CalendarPersonDto(a.UserId, names.NameOf(a.UserId), a.Source))
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.UserId, StringComparer.Ordinal).ToList(),
            daysOff?[day].Select(d => d.UserId).Order(StringComparer.Ordinal).ToList(),
            daysOff?[day].Where(d => d.Kind == DayOffKind.Unexpected).Select(d => d.UserId).Order(StringComparer.Ordinal).ToList())).ToList();

        var assignable = memberIds.Where(active.Contains).ToHashSet();
        var byPerson = assignments.ToLookup(a => a.UserId);
        var members = assignable.Union(assignments.Select(a => a.UserId)).Select(id => new CalendarMemberDto(
                id, names.NameOf(id), assignable.Contains(id), byPerson[id].Count(), byPerson[id].Count(a => AutoAssignPlanner.IsSpecial(a.Date, holidayDates))))
            .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.UserId, StringComparer.Ordinal).ToList();

        return new CalendarDto(
            teamId, reach.Team.Name, PhilippineTime.MonthText(first), today, CalendarRules.LastDay(today, settings), reach.CanManage,
            settings.GetInt(SettingNames.MembersPerDay), days, members, notes);
    }
}
