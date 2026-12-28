namespace TaskManagement.Application.Notifications;

/// <summary>Nobody is assigned to this team in this month (<c>yyyy-MM</c>). The front end writes the sentence.</summary>
public sealed record NotificationItem(Guid TeamId, string TeamName, string Month, bool Read);

/// <summary>A reminder of the caller that is due, on that date.</summary>
/// <param name="Time"><c>HH:mm</c>, or null.</param>
public sealed record ReminderItem(Guid EntryId, string Title, DateOnly Date, string? Time, bool Read);

/// <summary>The bell: at most <see cref="GetNotifications.MaxItems"/> of each kind, while both counts cover every one.</summary>
public sealed record NotificationsDto(IReadOnlyList<NotificationItem> Items, IReadOnlyList<ReminderItem> Reminders, int UnreadCount, int TotalCount);

public sealed record ReminderReadRequest(Guid EntryId, string? Date);

public sealed record NotificationReadRequest(Guid TeamId, string? Month);
