using TaskManagement.Domain.Audit;

namespace TaskManagement.Application.Audit;

/// <summary>One audit entry as the Audit log page shows it.</summary>
public sealed record AuditEntryDto(
    Guid Id, DateTimeOffset At, string? ActorId, string? ActorName, string Area, string Action, string Summary,
    string? TargetType, string? TargetId, string? TargetLabel, List<AuditChange> Changes, string? Username, string? IpAddress)
{
    public static AuditEntryDto From(AuditEntry e) =>
        new(e.Id, e.At, e.ActorId, e.ActorName, e.Area, e.Action, e.Summary, e.TargetType, e.TargetId, e.TargetLabel, e.Changes, e.Username, e.IpAddress);
}
