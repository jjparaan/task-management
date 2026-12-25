using TaskManagement.Infrastructure.Identity;
using TaskManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManagement.Infrastructure.Seeding;

public static class DatabaseInitializer
{
    /// <summary>
    /// Runs once at startup, before the first request: applies pending migrations when <c>Database:MigrateOnStartup</c> is
    /// true, seeds the roles and first accounts (and loads the permission cache), inserts missing built-in settings (and loads
    /// the settings cache). Each step runs in its own scope.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, IConfiguration configuration)
    {
        if (configuration.GetValue<bool>("Database:MigrateOnStartup"))
        {
            using var scope = services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        }

        using (var scope = services.CreateScope())
        {
            await IdentitySeeder.SeedAsync(scope.ServiceProvider, configuration);
        }

        using (var scope = services.CreateScope())
        {
            await SystemSettingsSeeder.SeedAsync(scope.ServiceProvider);
        }
    }
}
