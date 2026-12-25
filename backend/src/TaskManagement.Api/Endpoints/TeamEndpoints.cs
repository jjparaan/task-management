using TaskManagement.Api.Common;
using TaskManagement.Application.Teams;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Endpoints;

public static class TeamEndpoints
{
    public static IEndpointRouteBuilder MapTeams(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/teams").RequirePermission(Permissions.Teams);
        group.MapGet("/", async (ListTeams listTeams) => (await listTeams.ExecuteAsync()).ToOk());
        group.MapPost("/", async (SaveTeamRequest request, CreateTeam createTeam) =>
            (await createTeam.ExecuteAsync(request)).ToCreated(team => $"/api/admin/teams/{team.Id}"));
        group.MapPut("/{id:guid}", async (Guid id, SaveTeamRequest request, UpdateTeam updateTeam) =>
            (await updateTeam.ExecuteAsync(id, request)).ToOk());
        group.MapPost("/{id:guid}/archive", async (Guid id, ArchiveTeam archiveTeam) => (await archiveTeam.ExecuteAsync(id)).ToOk());
        group.MapPost("/{id:guid}/restore", async (Guid id, RestoreTeam restoreTeam) => (await restoreTeam.ExecuteAsync(id)).ToOk());
        return app;
    }
}
