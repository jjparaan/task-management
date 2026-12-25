using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Calendar;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Teams;

/// <summary>Changes a team's name, leads and members. Moving or removing a member removes their later assignments, after a confirmation.</summary>
public sealed class UpdateTeam(IAppDbContext db, IIdentityService identity, FutureAssignments future, IAuditLog audit, TimeProvider clock)
{
    public Task<Result<TeamDto>> ExecuteAsync(Guid id, SaveTeamRequest request) =>
        TeamRules.SaveAsync(id, request, db, identity, future, audit, clock);
}
