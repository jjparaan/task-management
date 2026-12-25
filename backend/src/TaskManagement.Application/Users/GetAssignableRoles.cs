using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Users;

/// <summary>The role names the Add and Edit user forms offer this caller.</summary>
public sealed class GetAssignableRoles(IIdentityService identity, IPermissionStore permissions)
{
    public async Task<Result<string[]>> ExecuteAsync(CurrentUser caller) =>
        UserPolicy.AssignableRoles(caller, await identity.ListRoleNamesAsync(), permissions);
}
