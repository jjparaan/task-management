using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Users;

/// <summary>An account as the Users screen shows it. <see cref="CanManage"/> is the caller's right over this account.</summary>
public record UserDto(
    string Id, string Username, string FullName, string[] Roles, bool IsActive, bool CanManage, bool IsLocked = false, bool CanUnlock = false)
{
    public static UserDto From(UserAccount user, CurrentUser caller, IPermissionStore permissions) =>
        new(user.Id, user.Username, user.FullName, user.Roles, user.IsActive, UserPolicy.CanManage(caller, user, permissions),
            user.IsLockedOut, user.IsLockedOut && UserPolicy.CanUnlock(caller, user));
}

/// <summary>
/// Every account with its roles. SuperAdmin accounts are listed only to a SuperAdmin: whoever holds the Users module
/// (a PM) cannot see that they exist.
/// </summary>
public sealed class ListUsers(IIdentityService identity, IPermissionStore permissions)
{
    public async Task<Result<List<UserDto>>> ExecuteAsync(CurrentUser caller) =>
        (await identity.ListUsersAsync())
            .Where(user => UserPolicy.CanSee(caller, user))
            .Select(user => UserDto.From(user, caller, permissions))
            .ToList();
}
