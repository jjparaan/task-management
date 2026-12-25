using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Calendar;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Users;

public record UpdateUserRequest(string FullName, string Role, bool IsActive, bool Confirm = false);

/// <summary>
/// Changes an account's name, role (to one the caller may assign) and whether it can sign in. The account's current sign-ins
/// end when its role or active flag changes. Deactivating someone removes their assignments after today, once confirmed. Only a SuperAdmin may change a PM's account.
/// </summary>
public sealed class UpdateUser(
    IIdentityService identity, IPermissionStore permissions, IAppDbContext db, FutureAssignments future, IAuditLog audit, ILogger<UpdateUser> logger)
{
    public async Task<Result<UserDto>> ExecuteAsync(string id, UpdateUserRequest request, CurrentUser caller)
    {
        var target = await identity.FindUserAsync(id);
        if (target is null || !UserPolicy.CanSee(caller, target)) return Result<UserDto>.NotFound();
        if (!UserPolicy.CanManage(caller, target, permissions)) return Result<UserDto>.Forbidden(UserPolicy.RefusalReason(caller, target));

        var errors = new ValidationErrors();
        var fullName = request.FullName?.Trim() ?? "";
        if (fullName.Length == 0) errors.Add("fullName", "Full name is required.");
        else if (fullName.Length > 200) errors.Add("fullName", "Full name must be 200 characters or fewer.");

        var currentRole = target.Roles.FirstOrDefault() ?? "";
        var assignable = UserPolicy.AssignableRoles(caller, await identity.ListRoleNamesAsync(), permissions);
        if (!assignable.Contains(request.Role)) errors.Add("role", UserPolicy.RoleUnavailableMessage);
        if (errors.Any) return errors;

        // The identity store saves through the same context, so the account and the assignments change together or not at all.
        await using var transaction = await db.BeginTransactionAsync();
        List<Assignment> removed = [];
        if (target.IsActive && !request.IsActive)
        {
            foreach (var teamId in await db.TeamMembers.Where(m => m.UserId == id).Select(m => m.TeamId).ToListAsync())
                await db.LockTeamAsync(teamId);
            removed = await future.FindAsync([id]);
            if (removed.Count > 0 && !request.Confirm) return FutureAssignments.Confirmation<UserDto>(removed);
            future.Remove(removed);
        }

        var updated = await identity.UpdateUserAsync(id, fullName, request.Role, request.IsActive);
        if (updated is null) return Result<UserDto>.NotFound();
        await transaction.CommitAsync();

        // Compared from the account as it was read and as the store now holds it; an edit that changed nothing records nothing.
        var changes = new ChangeSet()
            .Add("Full name", target.FullName, updated.FullName)
            .Add("Role", currentRole, updated.Roles.FirstOrDefault() ?? "")
            .Add("Active", target.IsActive, updated.IsActive)
            .Add("Assignments removed", null, removed.Count == 0 ? null : string.Join(", ", removed.Select(a => AuditText.Day(a.Date))));
        if (changes.Any)
            await audit.TryRecordAndSaveAsync(logger, new AuditRecord(
                AuditAreas.Users, "user.updated", $"Edited account {updated.Username}", "User", updated.Id, updated.Username,
                changes.ToList()), caller);

        return UserDto.From(updated, caller, permissions);
    }
}
