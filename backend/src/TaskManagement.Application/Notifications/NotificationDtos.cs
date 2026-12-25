namespace TaskManagement.Application.Notifications;

/// <summary>Nobody is assigned to this team in this month (<c>yyyy-MM</c>). The front end writes the sentence.</summary>
public sealed record NotificationItem(Guid TeamId, string TeamName, string Month, bool Read);

/// <summary>The bell: at most <see cref="GetNotifications.MaxItems"/> items, while both counts cover every one.</summary>
public sealed record NotificationsDto(IReadOnlyList<NotificationItem> Items, int UnreadCount, int TotalCount);

public sealed record NotificationReadRequest(Guid TeamId, string? Month);
