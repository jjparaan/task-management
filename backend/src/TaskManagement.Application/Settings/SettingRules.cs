using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Settings;

public record SystemSettingDto(Guid Id, string Name, string Value, string? Remarks, DateTimeOffset ModifiedOn);

/// <summary>Validation and loading shared by the settings use cases.</summary>
internal static class SettingRules
{
    public const int MaxNameLength = 100;
    public const int MaxTextLength = 500;

    /// <summary>
    /// The write is already committed when this runs, so a failed cache refresh must not turn the request into a 500
    /// (the client would think nothing was saved). It is logged; the cache catches up on the next write or restart.
    /// </summary>
    public static async Task TryRefreshAsync(ISystemSettings cache, IAppDbContext db, ILogger logger)
    {
        try
        {
            await cache.RefreshAsync(db);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The system settings were saved but the in-memory cache could not be refreshed; it keeps its previous values until the next successful refresh.");
        }
    }

    /// <summary>Trims and validates a value (required, length, and the built-in's type/range). Returns the text to store, or null on error.</summary>
    public static string? ValidateValue(ValidationErrors errors, string field, string settingName, string? raw)
    {
        var value = raw?.Trim() ?? "";
        // A text setting may be cleared; a request that sends no value at all is still missing one.
        var mayBeEmpty = raw is not null && SettingDefinitions.Find(settingName)?.Kind == SettingKind.Text;
        if (value.Length == 0 && !mayBeEmpty)
        {
            errors.Add(field, "Value is required.");
            return null;
        }
        if (value.Length > MaxTextLength)
        {
            errors.Add(field, $"Value must be {MaxTextLength} characters or fewer.");
            return null;
        }
        if (SettingDefinitions.Find(settingName) is { } definition)
        {
            if (!definition.TryNormalize(value, out var canonical, out var error))
            {
                errors.Add(field, error!);
                return null;
            }
            return canonical;
        }
        return value;
    }

    /// <summary>Trims the remarks; blank becomes null. Over-long remarks are an error (null is returned, which is also a valid value, so check <paramref name="errors"/>).</summary>
    public static string? ValidateRemarks(ValidationErrors errors, string field, string? raw)
    {
        var remarks = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
        if (remarks?.Length > MaxTextLength)
        {
            errors.Add(field, $"Remarks must be {MaxTextLength} characters or fewer.");
            return null;
        }
        return remarks;
    }

    public static async Task<List<SystemSettingDto>> LoadAllAsync(IAppDbContext db)
    {
        var rows = await db.SystemSettings.AsNoTracking().ToListAsync();
        // Ordinal on the upper-cased name: the same on every database collation, and the front end mirrors it when it inserts a row.
        return rows.OrderBy(s => s.NormalizedName, StringComparer.Ordinal).Select(ToDto).ToList();
    }

    public static SystemSettingDto ToDto(SystemSetting s) => new(s.Id, s.Name, s.Value, s.Remarks, s.ModifiedOn);
}
