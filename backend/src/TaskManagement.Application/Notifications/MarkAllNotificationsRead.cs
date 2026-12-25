using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Notifications;

/// <summary>Marks every notification of the caller read, also those past the listed ones: the badge counts them all. Not audited.</summary>
public sealed class MarkAllNotificationsRead(NotificationFeed feed)
{
    public async Task<Result<bool>> ExecuteAsync(CurrentUser caller)
    {
        await feed.MarkReadAsync(caller, await feed.LiveAsync(await feed.TeamsAsync(caller)));
        return true;
    }
}
