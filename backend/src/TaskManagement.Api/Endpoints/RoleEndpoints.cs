using TaskManagement.Api.Common;
using TaskManagement.Application.Common;
using TaskManagement.Application.Rbac;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Endpoints;

public static class RoleEndpoints
{
    public static IEndpointRouteBuilder MapRoles(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/roles").RequirePermission(Permissions.Roles);
        group.MapGet("/", List);
        group.MapPut("/", Update);
        group.MapPost("/", Create);
        group.MapDelete("/{name}", Delete);
        return app;
    }

    private static async Task<IResult> Create(CreateRoleRequest request, CreateRole createRole) =>
        (await createRole.ExecuteAsync(request)).ToOk();

    private static async Task<IResult> Delete(string name, DeleteRole deleteRole) =>
        (await deleteRole.ExecuteAsync(name)).ToOk();

    private static async Task<IResult> List(GetRoleMatrix getRoleMatrix) =>
        (await getRoleMatrix.ExecuteAsync()).ToOk();

    private static async Task<IResult> Update(UpdateRolesRequest request, UpdateRoleMatrix updateRoleMatrix) =>
        (await updateRoleMatrix.ExecuteAsync(request)).ToOk();

    /// <summary>Kept for the contract tests: the rule itself lives in <see cref="DbErrors.IsLostRace"/>.</summary>
    public static bool IsLostRace(Exception ex) => DbErrors.IsLostRace(ex);
}
