using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Settings;

// The id is text so a malformed one is reported on that item (items[i].id) instead of failing the whole request.
public record UpdateSettingItem(string? Id, string? Value, string? Remarks);

public record UpdateSettingsRequest(List<UpdateSettingItem?>? Items);

/// <summary>Edits the value and remarks of several settings at once: all of them are saved, or none.</summary>
public sealed class UpdateSettings(IAppDbContext db, TimeProvider clock, ISystemSettings cache, ILogger<UpdateSettings> logger, IAuditLog audit)
{
    public async Task<Result<List<SystemSettingDto>>> ExecuteAsync(UpdateSettingsRequest request)
    {
        var errors = new ValidationErrors();
        var items = request.Items;
        if (items is null || items.Count == 0)
            return errors.Add("items", "Provide at least one setting to update.");

        var ids = items.Select(i => ParseId(i?.Id)).Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
        var rows = await db.SystemSettings.Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id);

        // Validate every item first so one bad row saves nothing. Errors are keyed by the index in the request array.
        var seen = new HashSet<Guid>();
        var changes = new List<(SystemSetting Row, string Value, string? Remarks)>();
        for (var index = 0; index < items.Count; index++)
        {
            var key = $"items[{index}]";
            var item = items[index];
            if (string.IsNullOrWhiteSpace(item?.Id))
            {
                errors.Add($"{key}.id", "Setting id is required.");
                continue;
            }
            if (ParseId(item.Id) is not { } id)
            {
                errors.Add($"{key}.id", "Setting id is not valid.");
                continue;
            }
            if (!seen.Add(id))
            {
                errors.Add($"{key}.id", "This setting appears more than once.");
                continue;
            }
            if (!rows.TryGetValue(id, out var row))
            {
                errors.Add($"{key}.id", "Setting not found.");
                continue;
            }

            var value = SettingRules.ValidateValue(errors, $"{key}.value", row.Name, item.Value);
            var remarks = SettingRules.ValidateRemarks(errors, $"{key}.remarks", item.Remarks);
            if (value is not null && value != row.Value || remarks != row.Remarks)
                changes.Add((row, value ?? row.Value, remarks));
        }
        if (errors.Any) return errors;

        if (changes.Count > 0)
        {
            // Only rows whose value or remarks really changed move their ModifiedOn.
            var now = clock.GetUtcNow();
            foreach (var (row, value, remarks) in changes)
            {
                // One entry per setting whose value changed (a remarks-only edit is not a value change).
                if (value != row.Value)
                    audit.Record(new AuditRecord(
                        AuditAreas.Settings, "setting.updated", $"Changed setting {row.Name}", "Setting", row.Id.ToString(), row.Name,
                        new ChangeSet().Add("Value", row.Value, value).ToList()));
                row.Value = value;
                row.Remarks = remarks;
                row.ModifiedOn = now;
            }
            await db.SaveChangesAsync();
            await SettingRules.TryRefreshAsync(cache, db, logger);
        }

        return await SettingRules.LoadAllAsync(db);
    }

    private static Guid? ParseId(string? text) =>
        Guid.TryParse(text, out var id) && id != Guid.Empty ? id : null;
}
