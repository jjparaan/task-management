namespace TaskManagement.Domain.Calendar;

/// <summary>
/// Why a name was moved to another day, or traded places with someone. Kept with the calendar for later, and never changed: when the
/// person moves again there is another note.
/// </summary>
public class MoveNote
{
    public const int MaxReason = 200;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TeamId { get; set; }
    public string UserId { get; set; } = "";
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }

    /// <summary>Who went the other way; null for a plain move.</summary>
    public string? SwapUserId { get; set; }

    /// <summary>Null when none was given.</summary>
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string CreatedBy { get; set; } = "";
}
