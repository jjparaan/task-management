using TaskManagement.Application.Abstractions;
using TaskManagement.Domain.Auth;
using TaskManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Infrastructure.Caching;

/// <summary>
/// In-memory snapshot of the stored role grants, read synchronously on every authorization check so requests never
/// wait on the database. Loaded at startup by <see cref="IdentitySeeder"/>, refreshed after every successful write and
/// reloaded periodically by <see cref="PermissionCacheRefresher"/>, so a missed refresh, or a write made by another API
/// instance, is picked up within the refresh interval. A failed refresh keeps the previous snapshot.
/// SuperAdmin is not stored: it always has every registered permission, and it is the only role that can hold a
/// <see cref="PermissionDefinition.SuperAdminOnly"/> permission. Only PM (besides SuperAdmin) can hold an
/// <see cref="PermissionDefinition.PmOrAbove"/> one. A stored grant that breaks either rule is ignored.
/// </summary>
public class PermissionCache : IPermissionStore
{
    /// <summary>Pauses between the attempts to refresh after a write (so up to 4 attempts in all).</summary>
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(150), TimeSpan.FromMilliseconds(400)];

    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private volatile IReadOnlyDictionary<string, IReadOnlySet<string>> _grants = new Dictionary<string, IReadOnlySet<string>>();

    /// <summary>
    /// Replaces the snapshot with the current database contents. Query and publish are serialised, so with concurrent writes
    /// each refresh starts after its own commit and the last one to run publishes the newest data (never an older query result).
    /// </summary>
    public virtual async Task RefreshAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            var rows = await db.RolePermissions.AsNoTracking().ToListAsync(cancellationToken);
            _grants = rows.GroupBy(r => r.RoleName)
                .ToDictionary(g => g.Key, g => (IReadOnlySet<string>)g.Select(r => r.Permission).ToHashSet());
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    /// <summary>
    /// For after a committed write: refreshes with a few short retries and never throws (the write is already stored, so the
    /// request must still succeed). If every attempt fails the error is logged and the periodic refresher catches up.
    /// </summary>
    public async Task RefreshAfterWriteAsync(IAppDbContext db, ILogger logger)
    {
        var context = AppDbContext.From(db);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await RefreshAsync(context);
                return;
            }
            catch (Exception ex) when (attempt < RetryDelays.Length)
            {
                logger.LogWarning(ex, "Refreshing the permission cache after a write failed (attempt {Attempt}); retrying.", attempt + 1);
                await Task.Delay(RetryDelays[attempt]);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "The role permissions were saved but the in-memory cache could not be refreshed after {Attempts} attempts; it keeps its previous grants until the periodic refresh succeeds.", attempt + 1);
                return;
            }
        }
    }

    /// <summary>True when any of the roles has the permission.</summary>
    public bool Has(IEnumerable<string> roles, string permission)
    {
        var grants = _grants;
        foreach (var role in roles)
        {
            if (role == Roles.SuperAdmin && Permissions.IsKnown(permission)) return true;
            if (Permissions.IsGrantable(permission, role) && grants.TryGetValue(role, out var set) && set.Contains(permission)) return true;
        }
        return false;
    }

    /// <summary>The permissions held by any of the roles, in registry order.</summary>
    public string[] For(IEnumerable<string> roles)
    {
        var list = roles as IReadOnlyCollection<string> ?? roles.ToList();
        return Permissions.All.Where(p => Has(list, p.Key)).Select(p => p.Key).ToArray();
    }
}
