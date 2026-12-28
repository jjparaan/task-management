using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.MyCalendar;

namespace TaskManagement.Application.MyCalendar;

/// <summary>Puts a reminder or a note on the caller's own calendar. Not audited: it is private.</summary>
public sealed class AddMyEntry(IAppDbContext db, TimeProvider clock)
{
    public async Task<Result<MyEntrySavedDto>> ExecuteAsync(MyEntryRequest request, CurrentUser caller)
    {
        if (request.Kind is not { } kind || !Enum.IsDefined(kind)) return new ValidationErrors().Add("kind", "Choose a reminder or a note.");
        var entry = new CalendarEntry { UserId = caller.Id!, Kind = kind, CreatedAt = clock.GetUtcNow() };
        var errors = EntryInput.Apply(request, entry, isNew: true, PhilippineTime.Today(clock));
        if (errors.Any) return errors;

        db.CalendarEntries.Add(entry);
        await db.SaveChangesAsync();
        return new MyEntrySavedDto(entry.Id);
    }
}
