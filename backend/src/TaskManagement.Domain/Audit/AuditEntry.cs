namespace TaskManagement.Domain.Audit;

/// <summary>
/// One line of the audit log: who did what, and when. Entries are append-only and kept forever; nothing edits or deletes one.
/// The actor's name is copied at write time so the entry stays readable after the account is renamed or removed.
/// </summary>
public sealed class AuditEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset At { get; set; }
    public string? ActorId { get; set; }
    public string? ActorName { get; set; }
    public string Area { get; set; } = "";
    public string Action { get; set; } = "";
    public string Summary { get; set; } = "";
    public string? TargetType { get; set; }
    public string? TargetId { get; set; }
    public string? TargetLabel { get; set; }
    public List<AuditChange> Changes { get; set; } = [];

    /// <summary>The username typed at sign-in (sign-in entries only).</summary>
    public string? Username { get; set; }

    /// <summary>The caller's IP address (sign-in entries only).</summary>
    public string? IpAddress { get; set; }
}

/// <summary>One changed field with its values before and after, already formatted for display.</summary>
public sealed record AuditChange(string Field, string? Before, string? After);

/// <summary>The areas an entry can belong to, in the order the audit page lists them.</summary>
public static class AuditAreas
{
    public const string Calendar = "Calendar";
    public const string Teams = "Teams";
    public const string Holidays = "Holidays";
    public const string Users = "Users";
    public const string Roles = "Roles";
    public const string Settings = "Settings";
    public const string SignIn = "SignIn";

    public static readonly IReadOnlyList<string> All = [Calendar, Teams, Holidays, Users, Roles, Settings, SignIn];
}
