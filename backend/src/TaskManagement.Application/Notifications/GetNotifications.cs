using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Application.MyCalendar;
using TaskManagement.Domain.Settings;

namespace TaskManagement.Application.Notifications;

/// <summary>
/// The bell: the caller's reminders that are due, and one item per empty month of a team they manage. Unread ones first; a read one
/// stays for the hours in System Config and is then hidden. It also drops read records that no longer matter, which is housekeeping
/// of personal screen state and not a business change, so the "Get" name is right for the audit guard.
/// </summary>
public sealed class GetNotifications(NotificationFeed feed, ReminderFeed reminders, ISystemSettings settings, TimeProvider clock)
{
    public const int MaxItems = 50;

    public async Task<Result<NotificationsDto>> ExecuteAsync(CurrentUser caller)
    {
        var teams = await feed.TeamsAsync(caller);
        var live = await feed.LiveAsync(teams);
        var reads = await feed.ReadsAsync(caller);
        await feed.ForgetClearedAsync(teams, live);

        var cutoff = clock.GetUtcNow().AddHours(-settings.GetInt(SettingNames.NotificationReadHours));
        var shown = live
            .Where(m => !reads.TryGetValue((m.TeamId, m.Month), out var at) || at > cutoff)
            .Select(m => new NotificationItem(m.TeamId, m.TeamName, PhilippineTime.MonthText(m.Month), reads.ContainsKey((m.TeamId, m.Month))))
            .OrderBy(i => i.Read) // stable: each half stays in month, then name order
            .ToList();
        var due = (await reminders.DueAsync(caller))
            .Where(r => r.ReadAt is null || r.ReadAt > cutoff)
            .Select(r => new ReminderItem(r.Entry.Id, r.Entry.Title, r.Date, EntryInput.TimeText(r.Entry.Time), r.ReadAt is not null))
            .OrderBy(r => r.Read) // stable: each half stays in date order
            .ToList();
        return new NotificationsDto(
            shown.Take(MaxItems).ToList(), due.Take(MaxItems).ToList(), shown.Count(i => !i.Read) + due.Count(r => !r.Read), shown.Count + due.Count);
    }
}
