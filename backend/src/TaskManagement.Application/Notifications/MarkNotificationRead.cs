using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Calendar;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Notifications;

/// <summary>Marks one notification read for the caller; one that is not listed for them is ignored. Not audited: personal screen state.</summary>
public sealed class MarkNotificationRead(NotificationFeed feed)
{
    public async Task<Result<bool>> ExecuteAsync(NotificationReadRequest request, CurrentUser caller)
    {
        var errors = new ValidationErrors();
        if (!CalendarRules.TryMonth(request.Month, errors, out var month)) return errors;
        var live = await feed.LiveAsync(await feed.TeamsAsync(caller));
        await feed.MarkReadAsync(caller, live.Where(m => m.TeamId == request.TeamId && m.Month == month));
        return true;
    }
}
