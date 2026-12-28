using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Notifications;

/// <summary>Marks every notification of the caller read, also those past the listed ones: the badge counts them all. Not audited.</summary>
public sealed class MarkAllNotificationsRead(NotificationFeed feed, ReminderFeed reminders)
{
    public async Task<Result<bool>> ExecuteAsync(CurrentUser caller)
    {
        await feed.MarkReadAsync(caller, await feed.LiveAsync(await feed.TeamsAsync(caller)));
        await reminders.MarkReadAsync(await reminders.DueAsync(caller));
        return true;
    }
}
