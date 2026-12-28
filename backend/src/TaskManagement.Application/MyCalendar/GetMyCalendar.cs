using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Calendar;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.MyCalendar;
using TaskManagement.Domain.Settings;

namespace TaskManagement.Application.MyCalendar;

/// <summary>The caller's own month: their entries, and beside them the holidays, their assigned days and their days off.</summary>
public sealed class GetMyCalendar(IAppDbContext db, ISystemSettings settings, TimeProvider clock)
{
    public async Task<Result<MyCalendarDto>> ExecuteAsync(string? month, CurrentUser caller)
    {
        var today = PhilippineTime.Today(clock);
        var errors = new ValidationErrors();
        if (!CalendarRules.TryMonth(month ?? PhilippineTime.MonthText(today), errors, out var first)) return errors;
        var last = first.AddMonths(1).AddDays(-1);

        var holidays = await db.Holidays.AsNoTracking().Where(h => h.Date >= first && h.Date <= last).ToDictionaryAsync(h => h.Date, h => h.Name);
        var assigned = await db.Assignments.Where(a => a.UserId == caller.Id && a.Date >= first && a.Date <= last)
            .Join(db.Teams, a => a.TeamId, t => t.Id, (a, t) => new { a.Date, t.Name }).ToDictionaryAsync(a => a.Date, a => a.Name);
        var off = (await db.DaysOff.Where(d => d.UserId == caller.Id && d.Date >= first && d.Date <= last).Select(d => d.Date).ToListAsync()).ToHashSet();
        var days = Enumerable.Range(0, last.Day).Select(first.AddDays)
            .Select(day => new MyDayDto(day, AutoAssignPlanner.IsWeekend(day), holidays.GetValueOrDefault(day), assigned.GetValueOrDefault(day), off.Contains(day))).ToList();

        var entries = await db.CalendarEntries.AsNoTracking()
            .Where(e => e.UserId == caller.Id && e.Date <= last && (e.Date >= first || e.Repeat != RepeatRule.None) && (e.Until == null || e.Until >= first)).ToListAsync();
        var ids = entries.Select(e => e.Id).ToList();
        var skipped = (await db.CalendarEntrySkips.AsNoTracking().Where(s => ids.Contains(s.EntryId) && s.Date >= first && s.Date <= last).ToListAsync())
            .Select(s => (s.EntryId, s.Date)).ToHashSet();
        var shown = entries
            .SelectMany(e => Recurrence.Between(e, first, last).Where(date => !skipped.Contains((e.Id, date))).Select(date => (Entry: e, Date: date)))
            // On a day: what has a time first, by time, then the rest as they were added.
            .OrderBy(x => x.Date).ThenBy(x => x.Entry.Time is null).ThenBy(x => x.Entry.Time).ThenBy(x => x.Entry.CreatedAt)
            .Select(x => new MyEntryDto(
                x.Entry.Id, x.Entry.Kind, x.Entry.Title, x.Entry.Details, x.Date, x.Entry.Date, EntryInput.TimeText(x.Entry.Time), x.Entry.DaysBefore, x.Entry.Repeat, x.Entry.Until))
            .ToList();
        return new MyCalendarDto(PhilippineTime.MonthText(first), today, settings.GetInt(SettingNames.ReminderDaysBefore), days, shown);
    }
}
