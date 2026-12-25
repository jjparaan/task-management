using System.Text.RegularExpressions;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Settings;

public record CreateSettingRequest(string? Name, string? Value, string? Remarks);

/// <summary>Adds a setting. Names are snake_case, stored lowercase and unique ignoring case; a setting is never deleted.</summary>
public sealed partial class CreateSetting(IAppDbContext db, TimeProvider clock, ISystemSettings cache, ILogger<CreateSetting> logger, IAuditLog audit)
{
    // Matched against the trimmed, lower-cased name. \z, not $, so a trailing newline is not accepted.
    [GeneratedRegex(@"^[a-z][a-z0-9_]*\z")]
    private static partial Regex NamePattern();

    public async Task<Result<SystemSettingDto>> ExecuteAsync(CreateSettingRequest request)
    {
        var errors = new ValidationErrors();

        // Names are stored lowercase: "Shop_Foo" is created as "shop_foo".
        var name = (request.Name?.Trim() ?? "").ToLowerInvariant();
        if (name.Length == 0) errors.Add("name", "Name is required.");
        else if (name.Length > SettingRules.MaxNameLength) errors.Add("name", $"Name must be {SettingRules.MaxNameLength} characters or fewer.");
        else if (!NamePattern().IsMatch(name))
            errors.Add("name", "Use lowercase letters, digits and underscores, starting with a letter (e.g. audit_page_size).");
        else
        {
            var normalized = SystemSetting.Normalize(name);
            if (await db.SystemSettings.AnyAsync(s => s.NormalizedName == normalized))
                errors.Add("name", "A setting with this name already exists.");
        }

        var value = SettingRules.ValidateValue(errors, "value", name, request.Value);
        var remarks = SettingRules.ValidateRemarks(errors, "remarks", request.Remarks);
        if (errors.Any) return errors;

        var setting = new SystemSetting
        {
            Name = name,
            NormalizedName = SystemSetting.Normalize(name),
            Value = value!,
            Remarks = remarks,
            ModifiedOn = clock.GetUtcNow(),
        };
        db.SystemSettings.Add(setting);
        audit.Record(new AuditRecord(
            AuditAreas.Settings, "setting.created", $"Added setting {name}", "Setting", setting.Id.ToString(), name));
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return errors.Add("name", "A setting with this name already exists.");
        }

        await SettingRules.TryRefreshAsync(cache, db, logger);
        return SettingRules.ToDto(setting);
    }
}
