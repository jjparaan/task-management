namespace TaskManagement.Domain.Settings;

/// <summary>One tunable system setting. The name is fixed once created; only the value and remarks change.</summary>
public class SystemSetting
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";

    /// <summary>Upper-invariant copy of <see cref="Name"/>; carries the unique index so names are case-insensitively unique.</summary>
    public string NormalizedName { get; set; } = "";

    public string Value { get; set; } = "";
    public string? Remarks { get; set; }
    public DateTimeOffset ModifiedOn { get; set; }

    public static string Normalize(string name) => name.ToUpperInvariant();
}
