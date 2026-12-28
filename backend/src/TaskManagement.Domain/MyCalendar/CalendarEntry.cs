namespace TaskManagement.Domain.MyCalendar;

public enum EntryKind
{
    /// <summary>Goes to its owner's bell when it is due.</summary>
    Reminder,

    /// <summary>Text on a date; it never rings.</summary>
    Note,
}

public enum RepeatRule { None, Daily, Weekly, Monthly, Yearly }

/// <summary>
/// Something a person keeps on their own calendar. It is private: every read and write goes by the owner, no role opens someone
/// else's, and the audit log does not record it.
/// </summary>
public class CalendarEntry
{
    public const int MaxTitle = 120;
    public const int MaxDetails = 1000;
    public const int MaxDaysBefore = 30;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public EntryKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string? Details { get; set; }

    /// <summary>The day it is on; the first one when it repeats.</summary>
    public DateOnly Date { get; set; }

    /// <summary>Shown with it. The bell goes by the day.</summary>
    public TimeOnly? Time { get; set; }

    /// <summary>How many days before its date a reminder appears in the bell.</summary>
    public int DaysBefore { get; set; }
    public RepeatRule Repeat { get; set; }

    /// <summary>The last day a repeat may fall on; null when it has no end.</summary>
    public DateOnly? Until { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>One date of a repeating reminder that its owner deleted alone.</summary>
public class CalendarEntrySkip
{
    public Guid EntryId { get; set; }
    public DateOnly Date { get; set; }
}

/// <summary>The owner has read one date of a reminder in the bell.</summary>
public class ReminderRead
{
    public Guid EntryId { get; set; }
    public DateOnly Date { get; set; }

    /// <summary>When it was first read; reading it again never moves it.</summary>
    public DateTimeOffset ReadAt { get; set; }
}
