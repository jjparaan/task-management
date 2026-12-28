using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.MyCalendar;

namespace TaskManagement.Application.MyCalendar;

/// <summary>Deletes one of the caller's own entries, or a single date of one that repeats. Not audited: it is private.</summary>
public sealed class DeleteMyEntry(IAppDbContext db)
{
    /// <param name="date">The one date to delete; without it, all of them.</param>
    public async Task<Result<bool>> ExecuteAsync(Guid id, string? date, CurrentUser caller)
    {
        if (await db.CalendarEntries.SingleOrDefaultAsync(e => e.Id == id && e.UserId == caller.Id) is not { } entry) return Result<bool>.NotFound();
        if (date is null || entry.Repeat == RepeatRule.None)
        {
            db.CalendarEntries.Remove(entry); // its skipped dates and read marks go with it
        }
        else
        {
            if (!PhilippineTime.TryParseDay(date, out var day) || !Recurrence.Between(entry, day, day).Any())
                return new ValidationErrors().Add("date", "Choose one of its dates.");
            if (!await db.CalendarEntrySkips.AnyAsync(s => s.EntryId == id && s.Date == day)) db.CalendarEntrySkips.Add(new CalendarEntrySkip { EntryId = id, Date = day });
        }
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (DbErrors.IsLostRace(ex))
        {
            db.ChangeTracker.Clear(); // a second tab was first: it is gone already
        }
        return true;
    }
}
