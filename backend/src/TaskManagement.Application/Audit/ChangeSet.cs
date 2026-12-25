using System.Globalization;
using TaskManagement.Domain.Audit;

namespace TaskManagement.Application.Audit;

/// <summary>Collects the fields that really changed, formatted for display. A pair whose two sides format the same is skipped.</summary>
public sealed class ChangeSet
{
    private readonly List<AuditChange> _changes = [];

    public bool Any => _changes.Count > 0;

    public ChangeSet Add(string field, object? before, object? after)
    {
        var from = Format(before);
        var to = Format(after);
        if (from != to) _changes.Add(new AuditChange(field, from, to));
        return this;
    }

    public IReadOnlyList<AuditChange> ToList() => _changes.ToList();

    private static string? Format(object? value) => value switch
    {
        null => null,
        bool b => b ? "Yes" : "No",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture),
    };
}
