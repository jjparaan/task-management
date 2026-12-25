using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Settings;

/// <summary>Every stored setting (built-in or added by an administrator), ordered by name.</summary>
public sealed class ListSettings(IAppDbContext db)
{
    public async Task<Result<List<SystemSettingDto>>> ExecuteAsync() => await SettingRules.LoadAllAsync(db);
}
