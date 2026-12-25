using System.Globalization;
using TaskManagement.Application.Abstractions;
using TaskManagement.Domain.Settings;
using TaskManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Infrastructure.Caching;

/// <summary>
/// In-memory snapshot of the system settings with synchronous typed getters, so hot paths (the rate limiter, endpoints)
/// never touch the database. The snapshot is loaded at startup by <see cref="SystemSettingsSeeder"/> and refreshed after every
/// successful write. It is process-local: with several API instances, the others pick a change up only when they restart
/// (or write a setting themselves).
/// </summary>
public class SystemSettingsCache : ISystemSettings
{
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private volatile IReadOnlyDictionary<string, string> _values = new Dictionary<string, string>();

    /// <summary>
    /// Replaces the snapshot with the current database contents. Query and publish are serialised, so with concurrent writes
    /// each refresh starts after its own commit and the last one to run publishes the newest data (never an older query result).
    /// </summary>
    public virtual async Task RefreshAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            var rows = await db.SystemSettings.AsNoTracking()
                .Select(s => new { s.NormalizedName, s.Value })
                .ToListAsync(cancellationToken);
            _values = rows.ToDictionary(r => r.NormalizedName, r => r.Value);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    Task ISystemSettings.RefreshAsync(IAppDbContext db, CancellationToken cancellationToken) =>
        RefreshAsync(AppDbContext.From(db), cancellationToken);

    /// <summary>A built-in integer setting. A missing or invalid (unparsable, out of range) value gives the built-in default.</summary>
    public int GetInt(string name)
    {
        var definition = Definition(name, SettingKind.Integer);
        if (_values.TryGetValue(SystemSetting.Normalize(name), out var text)
            && int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
            && value >= definition.Min && value <= definition.Max)
            return value;
        return int.Parse(definition.DefaultValue, CultureInfo.InvariantCulture);
    }

    /// <summary>A built-in decimal setting. A missing or invalid (unparsable, out of range) value gives the built-in default.</summary>
    public decimal GetDecimal(string name)
    {
        var definition = Definition(name, SettingKind.Decimal);
        if (_values.TryGetValue(SystemSetting.Normalize(name), out var text)
            && decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            && value >= definition.Min && value <= definition.Max)
            return value;
        return decimal.Parse(definition.DefaultValue, CultureInfo.InvariantCulture);
    }

    /// <summary>A built-in list setting. A missing or unreadable (not 1 to 6 whole numbers in range) value gives the built-in default.</summary>
    public IReadOnlyList<int> GetIntList(string name)
    {
        var definition = Definition(name, SettingKind.IntegerList);
        if (_values.TryGetValue(SystemSetting.Normalize(name), out var text) && definition.ParseList(text) is { } stored)
            return stored;
        return definition.ParseList(definition.DefaultValue)!;
    }

    /// <summary>A built-in text setting. A missing or over-long stored value gives the built-in default.</summary>
    public string GetText(string name)
    {
        var definition = Definition(name, SettingKind.Text);
        return _values.TryGetValue(SystemSetting.Normalize(name), out var text) && text.Length <= definition.Max
            ? text
            : definition.DefaultValue;
    }

    // Asking for a name that is not a built-in of the right kind is a programming error, not bad data.
    private static SettingDefinition Definition(string name, SettingKind kind) =>
        SettingDefinitions.Find(name) is { } definition && definition.Kind == kind
            ? definition
            : throw new ArgumentException($"'{name}' is not a built-in {kind} setting.", nameof(name));
}
