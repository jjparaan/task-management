using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.MyCalendar;

namespace TaskManagement.Application.Notifications;

/// <summary>A reminder that is due, on the latest of its dates that is.</summary>
public sealed record DueReminder(CalendarEntry Entry, DateOnly Date, DateTimeOffset? ReadAt);

/// <summary>The caller's own reminders for the bell, shared by the list and the read calls.</summary>
public sealed class ReminderFeed(IAppDbContext db, TimeProvider clock)
{
    /// <summary>
    /// Every reminder of the caller that is due, soonest date first. One is due from the start of the day that is <c>DaysBefore</c>
    /// days before its date. A repeating one is listed once: a newer date takes the place of an older one.
    /// </summary>
    public async Task<List<DueReminder>> DueAsync(CurrentUser caller)
    {
        var today = PhilippineTime.Today(clock);
        var furthest = today.AddDays(CalendarEntry.MaxDaysBefore);
        var entries = await db.CalendarEntries.AsNoTracking().Where(e => e.UserId == caller.Id && e.Kind == EntryKind.Reminder && e.Date <= furthest).ToListAsync();
        var ids = entries.Select(e => e.Id).ToList();
        var skips = (await db.CalendarEntrySkips.AsNoTracking().Where(s => ids.Contains(s.EntryId)).ToListAsync()).ToLookup(s => s.EntryId, s => s.Date);
        var reads = (await db.ReminderReads.AsNoTracking().Where(r => ids.Contains(r.EntryId)).ToListAsync()).ToDictionary(r => (r.EntryId, r.Date), r => r.ReadAt);

        var due = new List<DueReminder>();
        foreach (var entry in entries)
            if (Recurrence.LastUpTo(entry, today.AddDays(entry.DaysBefore), skips[entry.Id].ToHashSet()) is { } date)
                due.Add(new DueReminder(entry, date, reads.TryGetValue((entry.Id, date), out var at) ? at : null));
        return due.OrderBy(d => d.Date).ThenBy(d => d.Entry.Time is null).ThenBy(d => d.Entry.Time).ThenBy(d => d.Entry.CreatedAt).ToList();
    }

    /// <summary>Records the unread ones among <paramref name="reminders"/> as read. Marks of earlier dates are of no more use, so they go.</summary>
    public async Task MarkReadAsync(IEnumerable<DueReminder> reminders)
    {
        foreach (var reminder in reminders.Where(r => r.ReadAt is null))
        {
            db.ReminderReads.RemoveRange(await db.ReminderReads.Where(r => r.EntryId == reminder.Entry.Id && r.Date != reminder.Date).ToListAsync());
            db.ReminderReads.Add(new ReminderRead { EntryId = reminder.Entry.Id, Date = reminder.Date, ReadAt = clock.GetUtcNow() });
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (DbErrors.IsLostRace(ex))
            {
                db.ChangeTracker.Clear(); // a second tab was first: it is read already
            }
        }
    }
}
