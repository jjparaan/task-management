using System.Globalization;
using TaskManagement.Domain.Settings;
using TaskManagement.Infrastructure.Caching;
using TaskManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace TaskManagement.Infrastructure.Seeding;

public static class SystemSettingsSeeder
{
    /// <summary>
    /// Inserts any built-in setting that is missing (never overwrites an existing value) and loads the in-memory cache.
    /// Runs after migrations in every environment.
    /// </summary>
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var clock = services.GetRequiredService<TimeProvider>();
        var cache = services.GetRequiredService<SystemSettingsCache>();

        var existing = (await db.SystemSettings.AsNoTracking().Select(s => s.NormalizedName).ToListAsync()).ToHashSet();
        var now = clock.GetUtcNow();
        var missing = SettingDefinitions.All
            .Where(d => !existing.Contains(SystemSetting.Normalize(d.Name)))
            .Select(d => new SystemSetting
            {
                Name = d.Name,
                NormalizedName = SystemSetting.Normalize(d.Name),
                Value = d.DefaultValue,
                Remarks = d.Remarks,
                ModifiedOn = now,
            })
            .ToList();

        if (missing.Count > 0)
        {
            db.SystemSettings.AddRange(missing);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Another instance seeded the same rows at the same moment; theirs win and the cache load below picks them up.
            }
        }

        await cache.RefreshAsync(db);
    }
}
