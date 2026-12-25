using System.Security.Claims;
using TaskManagement.Api.Common;
using TaskManagement.Application.Users;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Endpoints;

public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUsers(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/users").RequirePermission(Permissions.Users);
        group.MapGet("/", List);
        group.MapGet("/roles", AssignableRoles);
        group.MapPost("/", Create);
        group.MapPut("/{id}", Update);
        group.MapPost("/{id}/password", ResetPassword);
        group.MapPost("/{id}/unlock", Unlock);
        return app;
    }

    private static async Task<IResult> Unlock(string id, ClaimsPrincipal caller, UnlockUser unlockUser) =>
        (await unlockUser.ExecuteAsync(id, caller.ToCurrentUser())).ToOk();

    private static async Task<IResult> List(ClaimsPrincipal caller, ListUsers listUsers) =>
        (await listUsers.ExecuteAsync(caller.ToCurrentUser())).ToOk();

    private static async Task<IResult> Update(string id, UpdateUserRequest request, ClaimsPrincipal caller, UpdateUser updateUser) =>
        (await updateUser.ExecuteAsync(id, request, caller.ToCurrentUser())).ToOk();

    private static async Task<IResult> ResetPassword(
        string id, ResetUserPasswordRequest request, ClaimsPrincipal caller, ResetUserPassword resetUserPassword) =>
        (await resetUserPassword.ExecuteAsync(id, request, caller.ToCurrentUser())).ToHttp(_ => Results.NoContent());

    private static async Task<IResult> AssignableRoles(ClaimsPrincipal caller, GetAssignableRoles getAssignableRoles) =>
        (await getAssignableRoles.ExecuteAsync(caller.ToCurrentUser())).ToOk();

    private static async Task<IResult> Create(CreateUserRequest request, ClaimsPrincipal caller, CreateUser createUser) =>
        (await createUser.ExecuteAsync(request, caller.ToCurrentUser())).ToCreated(user => $"/api/admin/users/{user.Id}");
}
