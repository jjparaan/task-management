using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.MyCalendar;

/// <summary>Changes one of the caller's own entries, every date of it when it repeats. Not audited: it is private.</summary>
public sealed class UpdateMyEntry(IAppDbContext db, TimeProvider clock)
{
    public async Task<Result<MyEntrySavedDto>> ExecuteAsync(Guid id, MyEntryRequest request, CurrentUser caller)
    {
        if (await db.CalendarEntries.SingleOrDefaultAsync(e => e.Id == id && e.UserId == caller.Id) is not { } entry) return Result<MyEntrySavedDto>.NotFound();
        var (date, repeat, time, daysBefore) = (entry.Date, entry.Repeat, entry.Time, entry.DaysBefore);
        var errors = EntryInput.Apply(request, entry, isNew: false, PhilippineTime.Today(clock));
        if (errors.Any) return errors;

        // A new schedule starts afresh: dates deleted from the old one say nothing about it, and it has not been read yet.
        var moved = date != entry.Date || repeat != entry.Repeat;
        if (moved) db.CalendarEntrySkips.RemoveRange(await db.CalendarEntrySkips.Where(s => s.EntryId == id).ToListAsync());
        if (moved || time != entry.Time || daysBefore != entry.DaysBefore) db.ReminderReads.RemoveRange(await db.ReminderReads.Where(r => r.EntryId == id).ToListAsync());
        await db.SaveChangesAsync();
        return new MyEntrySavedDto(id);
    }
}
