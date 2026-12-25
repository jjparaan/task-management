using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Auth;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Users;

public record CreateUserRequest(string Username, string FullName, string Password, string Role);

/// <summary>Creates an account with a role the caller may assign (see <see cref="UserPolicy.AssignableRoles"/>).</summary>
public sealed class CreateUser(IIdentityService identity, IPermissionStore permissions, IAuditLog audit, ILogger<CreateUser> logger)
{
    public async Task<Result<UserDto>> ExecuteAsync(CreateUserRequest request, CurrentUser caller)
    {
        var errors = new ValidationErrors();
        var username = request.Username?.Trim() ?? "";
        var fullName = request.FullName?.Trim() ?? "";
        if (username.Length == 0) errors.Add("username", "Username is required.");
        if (fullName.Length == 0) errors.Add("fullName", "Full name is required.");
        if (string.IsNullOrEmpty(request.Password)) errors.Add("password", "Password is required.");
        var assignable = UserPolicy.AssignableRoles(caller, await identity.ListRoleNamesAsync(), permissions);
        if (!assignable.Contains(request.Role)) errors.Add("role", UserPolicy.RoleUnavailableMessage);
        if (errors.Any) return errors;

        var outcome = await identity.CreateUserAsync(username, fullName, request.Password, request.Role);
        if (!outcome.Succeeded)
        {
            // The store's own rules: password rules are reported on the password, everything else on the username.
            foreach (var failure in outcome.Failures)
                errors.Add(failure.Code.StartsWith("Password") ? "password" : "username", failure.Description);
            return errors;
        }

        await audit.TryRecordAndSaveAsync(logger, new AuditRecord(
            AuditAreas.Users, "user.created", $"Created account {username} ({request.Role})", "User", outcome.User!.Id, username), caller);

        return new UserDto(outcome.User!.Id, username, fullName, [request.Role], IsActive: true, CanManage: true);
    }
}
