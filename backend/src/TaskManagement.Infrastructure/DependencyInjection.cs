using TaskManagement.Application.Abstractions;
using TaskManagement.Infrastructure.Caching;
using TaskManagement.Infrastructure.Identity;
using TaskManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManagement.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the implementations of every Application port: the EF Core context (PostgreSQL), ASP.NET Core Identity, the
    /// JWT issuer, the permission and settings caches with the periodic permission refresher, and the system clock.
    /// Configuration (the connection string, <c>Jwt</c>, <c>Rbac:RefreshSeconds</c>) is read lazily from the container's
    /// <see cref="IConfiguration"/>, so a test host can still override it after Program has run.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddDbContext<AppDbContext>((sp, options) =>
            options.UseNpgsql(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddSingleton<ITextSearch, PostgresTextSearch>();
        services.AddSingleton(TimeProvider.System);

        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.Section)
            .Validate(o => o.Key.Length >= 32, "Jwt:Key must be at least 32 characters.")
            .ValidateOnStart();
        services.AddSingleton<ITokenService, TokenService>();

        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = false;
                options.Password.RequiredLength = 8;
                // Three wrong passwords in a row lock the account until a SuperAdmin unlocks it (a lock that never expires on
                // its own; IdentityService shortens it for SuperAdmin accounts, which nobody else can unlock).
                options.Lockout.MaxFailedAccessAttempts = IdentityService.MaxFailedAttempts;
                options.Lockout.DefaultLockoutTimeSpan = IdentityService.IndefiniteLock;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<IIdentityService, IdentityService>();

        // The ports resolve through the concrete caches, so a host that replaces a cache (as the tests do) replaces the port too.
        services.AddSingleton<PermissionCache>();
        services.AddSingleton<IPermissionStore>(sp => sp.GetRequiredService<PermissionCache>());
        services.AddHostedService<PermissionCacheRefresher>();
        services.AddSingleton<SystemSettingsCache>();
        services.AddSingleton<ISystemSettings>(sp => sp.GetRequiredService<SystemSettingsCache>());

        return services;
    }
}
