using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Auth;

public record MeResponse(string Id, string Username, string FullName, string[] Roles, string[] Permissions);

/// <summary>
/// The signed-in caller. Permissions are judged now from the stored grants (not from the token), so a change shows without
/// signing in again.
/// </summary>
public sealed class GetMe(IPermissionStore permissions)
{
    public Result<MeResponse> Execute(CurrentUser caller)
    {
        var roles = caller.Roles.ToArray();
        return new MeResponse(caller.Id!, caller.Username!, caller.Name ?? "", roles, permissions.For(roles));
    }
}
