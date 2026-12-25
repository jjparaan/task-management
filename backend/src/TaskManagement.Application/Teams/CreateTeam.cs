using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Calendar;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Teams;

/// <summary>Adds a team. A member who is in another team is moved, after a confirmation when that removes later assignments.</summary>
public sealed class CreateTeam(IAppDbContext db, IIdentityService identity, FutureAssignments future, IAuditLog audit, TimeProvider clock)
{
    public Task<Result<TeamDto>> ExecuteAsync(SaveTeamRequest request) =>
        TeamRules.SaveAsync(null, request, db, identity, future, audit, clock);
}
