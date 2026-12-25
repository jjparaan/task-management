namespace TaskManagement.Application.Common;

/// <summary>
/// Collects field errors, keyed by the camelCase field name the client sent (e.g. <c>items[0].id</c>). The API turns them
/// into an RFC 7807 validation problem (HTTP 400).
/// </summary>
public sealed class ValidationErrors
{
    private readonly Dictionary<string, List<string>> _errors = new();

    public bool Any => _errors.Count > 0;

    public ValidationErrors Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var list))
            _errors[field] = list = new List<string>();
        list.Add(message);
        return this;
    }

    /// <summary>The errors per field, in the order the fields were first reported.</summary>
    public Dictionary<string, string[]> ToDictionary() =>
        _errors.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray());
}
