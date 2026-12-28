using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Notifications;

/// <summary>Marks one date of the caller's own reminder read; one that is not in their bell is ignored. Not audited: personal screen state.</summary>
public sealed class MarkReminderRead(ReminderFeed reminders)
{
    public async Task<Result<bool>> ExecuteAsync(ReminderReadRequest request, CurrentUser caller)
    {
        if (!PhilippineTime.TryParseDay(request.Date, out var date)) return new ValidationErrors().Add("date", "Choose a date.");
        await reminders.MarkReadAsync((await reminders.DueAsync(caller)).Where(r => r.Entry.Id == request.EntryId && r.Date == date));
        return true;
    }
}
