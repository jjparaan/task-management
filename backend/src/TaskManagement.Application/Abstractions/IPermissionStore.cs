using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Abstractions;

/// <summary>
/// The role grants, read from an in-memory snapshot so a check never waits on the database. SuperAdmin always holds every
/// registered permission and is the only role that can hold a SuperAdmin-only one.
/// </summary>
public interface IPermissionStore
{
    /// <summary>True when any of the roles has the permission.</summary>
    bool Has(IEnumerable<string> roles, string permission);

    /// <summary>The permissions held by any of the roles, in registry order.</summary>
    string[] For(IEnumerable<string> roles);

    /// <summary>
    /// For after a committed write: reloads the snapshot from <paramref name="db"/> with a few short retries and never throws
    /// (the write is already stored, so the request must still succeed). A final failure is logged to <paramref name="logger"/>.
    /// </summary>
    Task RefreshAfterWriteAsync(IAppDbContext db, ILogger logger);
}
