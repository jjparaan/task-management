namespace TaskManagement.Domain.Calendar;

public enum AssignmentSource
{
    /// <summary>Chosen by a person; auto-assign never removes it.</summary>
    Manual,

    /// <summary>Placed by auto-assign; "Redo auto-assigned days" may replace it.</summary>
    Auto,
}

/// <summary>One person available on one Philippine day. A person has at most one per day, whatever the team.</summary>
public class Assignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TeamId { get; set; }
    public string UserId { get; set; } = "";
    public DateOnly Date { get; set; }
    public AssignmentSource Source { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string CreatedBy { get; set; } = "";
}

public enum DayOffKind
{
    /// <summary>Known beforehand.</summary>
    Planned,

    /// <summary>The person suddenly could not come.</summary>
    Unexpected,
}

/// <summary>A day a person cannot be assigned. No reason is kept, only whether it was planned.</summary>
public class DayOff
{
    public string UserId { get; set; } = "";
    public DateOnly Date { get; set; }
    public DayOffKind Kind { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string CreatedBy { get; set; } = "";
}

/// <summary>A holiday for every team.</summary>
public class Holiday
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly Date { get; set; }
    public string Name { get; set; } = "";
}
