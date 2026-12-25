using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Users;

public record ResetUserPasswordRequest(string NewPassword);

/// <summary>Gives an account a new password (the store applies its password rules) and ends its current sign-ins.</summary>
public sealed class ResetUserPassword(IIdentityService identity, IPermissionStore permissions, IAuditLog audit, ILogger<ResetUserPassword> logger)
{
    public async Task<Result<bool>> ExecuteAsync(string id, ResetUserPasswordRequest request, CurrentUser caller)
    {
        var target = await identity.FindUserAsync(id);
        if (target is null || !UserPolicy.CanSee(caller, target)) return Result<bool>.NotFound();
        if (!UserPolicy.CanManage(caller, target, permissions)) return Result<bool>.Forbidden(UserPolicy.RefusalReason(caller, target));

        if (string.IsNullOrEmpty(request.NewPassword)) return new ValidationErrors().Add("newPassword", "Password is required.");

        var failures = await identity.ResetPasswordAsync(id, request.NewPassword);
        if (failures is null) return Result<bool>.NotFound();
        if (failures.Count > 0)
        {
            var errors = new ValidationErrors();
            foreach (var failure in failures) errors.Add("newPassword", failure.Description);
            return errors;
        }

        // Only who and which account: the new password is never read into the entry.
        await audit.TryRecordAndSaveAsync(logger, new AuditRecord(
            AuditAreas.Users, "user.password_reset", $"Reset the password of {target.Username}", "User", target.Id, target.Username), caller);
        return true;
    }
}
