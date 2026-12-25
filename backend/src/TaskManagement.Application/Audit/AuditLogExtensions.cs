using TaskManagement.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Audit;

public static class AuditLogExtensions
{
    /// <summary>
    /// Records an entry for an action that saves on its own (an account or role the identity store already saved, a sign-in) and saves it
    /// at once. A failure here is logged and swallowed: the change stands, and the person who made it is not
    /// told it failed. The log stops tracking the entry that did not save, so nothing later in the request can try to write it again.
    /// </summary>
    public static async Task TryRecordAndSaveAsync(
        this IAuditLog audit, ILogger logger, AuditRecord record, CurrentUser? actor = null)
    {
        try
        {
            await audit.RecordAndSaveAsync(record, actor);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The audit entry {Action} could not be saved; the change itself was kept.", record.Action);
        }
    }
}
