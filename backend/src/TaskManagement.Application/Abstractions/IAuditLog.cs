using TaskManagement.Domain.Audit;

namespace TaskManagement.Application.Abstractions;

/// <summary>What a use case reports to the audit log. The log fills in the time, the actor and the length limits.</summary>
public sealed record AuditRecord(
    string Area,
    string Action,
    string Summary,
    string? TargetType = null,
    string? TargetId = null,
    string? TargetLabel = null,
    IReadOnlyList<AuditChange>? Changes = null,
    string? Username = null);

/// <summary>The signed-in caller of the current request, if any.</summary>
public interface ICurrentActor
{
    CurrentUser? Current { get; }

    /// <summary>The caller's IP address; kept on sign-in entries only.</summary>
    string? IpAddress { get; }
}

/// <summary>The audit log port. Entries are append-only: there is no way to edit or delete one.</summary>
public interface IAuditLog
{
    /// <summary>Adds the entry to the unit of work; the caller's own SaveChanges commits it with the change.</summary>
    void Record(AuditRecord record, CurrentUser? actor = null);

    /// <summary>Adds and saves at once (for actions Identity saves itself, and for sign-ins).</summary>
    Task RecordAndSaveAsync(AuditRecord record, CurrentUser? actor = null, CancellationToken ct = default);
}
