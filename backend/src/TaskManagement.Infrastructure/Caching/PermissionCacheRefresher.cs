using TaskManagement.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;


namespace TaskManagement.Infrastructure.Caching;

/// <summary>
/// Reloads the permission snapshot every <c>Rbac:RefreshSeconds</c> (default 30, minimum 1). This bounds how long a revocation can
/// stay ineffective after a failed post-write refresh, and how stale another API instance can be after a grant change elsewhere.
/// A failure is logged and the loop carries on with the previous snapshot.
/// </summary>
public sealed class PermissionCacheRefresher(
    IServiceScopeFactory scopes, PermissionCache cache, IConfiguration configuration, ILogger<PermissionCacheRefresher> logger)
    : BackgroundService
{
    public const int DefaultSeconds = 30;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = Math.Max(1, configuration.GetValue("Rbac:RefreshSeconds", DefaultSeconds));
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await cache.RefreshAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "The periodic permission cache refresh failed; the previous grants stay in effect.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
    }
}
