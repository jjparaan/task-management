using TaskManagement.Application.Abstractions;
using TaskManagement.Domain.Audit;

namespace TaskManagement.Application.Audit;

/// <summary>
/// Adds audit entries to the unit of work. It never throws on long text (it truncates to the column limits) and it never
/// stores anything but what the caller passes in.
/// </summary>
public sealed class AuditLog(IAppDbContext db, TimeProvider clock, ICurrentActor currentActor) : IAuditLog
{
    private const int SummaryMax = 500, ChangeValueMax = 500, TargetLabelMax = 200, ActorNameMax = 200, UsernameMax = 100,
        IpAddressMax = 64, AreaMax = 30, ActionMax = 60, TargetTypeMax = 40, TargetIdMax = 64;

    public void Record(AuditRecord record, CurrentUser? actor = null) => db.AuditEntries.Add(Build(record, actor));

    private AuditEntry Build(AuditRecord record, CurrentUser? actor)
    {
        // A sign-in is made by someone who is not signed in as anyone yet: the HTTP caller (who may carry a stored token from
        // another session) is never its actor. Only the account that just signed in is passed in, explicitly.
        var who = record.Area == AuditAreas.SignIn ? actor : actor ?? currentActor.Current;
        return new AuditEntry
        {
            At = clock.GetUtcNow(),
            ActorId = who?.Id,
            ActorName = who is null ? null : Cut(NameOf(who), ActorNameMax),
            Area = Cut(record.Area, AreaMax)!,
            Action = Cut(record.Action, ActionMax)!,
            Summary = Cut(record.Summary, SummaryMax)!,
            TargetType = Cut(record.TargetType, TargetTypeMax),
            TargetId = Cut(record.TargetId, TargetIdMax),
            TargetLabel = Cut(record.TargetLabel, TargetLabelMax),
            Changes = (record.Changes ?? [])
                .Select(c => new AuditChange(c.Field, Cut(c.Before, ChangeValueMax), Cut(c.After, ChangeValueMax)))
                .ToList(),
            Username = Cut(record.Username, UsernameMax),
            IpAddress = record.Area == AuditAreas.SignIn ? Cut(currentActor.IpAddress, IpAddressMax) : null,
        };
    }

    public async Task RecordAndSaveAsync(AuditRecord record, CurrentUser? actor = null, CancellationToken ct = default)
    {
        var entry = Build(record, actor);
        db.AuditEntries.Add(entry);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            // Stop tracking the entry that did not save: the context lives for the whole request, and a later SaveChanges
            // (or a retry) must not try to write it again. Removing an entry that was only ever Added just detaches it.
            db.AuditEntries.Remove(entry);
            throw;
        }
    }

    private static string NameOf(CurrentUser user) =>
        !string.IsNullOrWhiteSpace(user.Name) ? user.Name : !string.IsNullOrWhiteSpace(user.Username) ? user.Username : "Unknown";

    private static string? Cut(string? text, int max) => text is { } t && t.Length > max ? t[..max] : text;
}
