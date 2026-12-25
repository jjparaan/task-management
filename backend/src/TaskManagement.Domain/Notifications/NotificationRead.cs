namespace TaskManagement.Domain.Notifications;

/// <summary>
/// One person has read that a team's month is empty. Notifications are worked out live and never stored; this record is the only
/// state. It goes when the month is no longer listed, so the same month empty again is unread again.
/// </summary>
public class NotificationRead
{
    public string UserId { get; set; } = "";
    public Guid TeamId { get; set; }

    /// <summary>The first day of the month.</summary>
    public DateOnly Month { get; set; }

    /// <summary>When it was first read; reading it again never moves it.</summary>
    public DateTimeOffset ReadAt { get; set; }
}
