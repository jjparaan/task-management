using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Users;

/// <summary>
/// Lifts the lock an account earned with repeated wrong passwords. Only a SuperAdmin may do it; unlocking an account that is
/// not locked changes nothing.
/// </summary>
public sealed class UnlockUser(IIdentityService identity, IPermissionStore permissions, IAuditLog audit, ILogger<UnlockUser> logger)
{
    public async Task<Result<UserDto>> ExecuteAsync(string id, CurrentUser caller)
    {
        var target = await identity.FindUserAsync(id);
        if (target is null || !UserPolicy.CanSee(caller, target)) return Result<UserDto>.NotFound();
        if (!UserPolicy.CanUnlock(caller, target))
            return Result<UserDto>.Forbidden(target.Id == caller.Id
                ? "You cannot change your own account here."
                : "Only a SuperAdmin can unlock accounts.");

        var wasLocked = target.IsLockedOut; // read before the unlock: only a lock that was really lifted is worth an entry
        var unlocked = await identity.UnlockUserAsync(id);
        if (unlocked is null) return Result<UserDto>.NotFound();

        if (wasLocked)
            await audit.TryRecordAndSaveAsync(logger, new AuditRecord(
                AuditAreas.Users, "user.unlocked", $"Unlocked account {unlocked.Username}", "User", unlocked.Id, unlocked.Username), caller);
        return UserDto.From(unlocked, caller, permissions);
    }
}
