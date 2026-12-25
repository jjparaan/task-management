using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;

namespace TaskManagement.Application.Teams;

/// <summary>Hides a team from planning. It keeps its history and can be restored; a team with members is refused.</summary>
public sealed class ArchiveTeam(IAppDbContext db, IIdentityService identity, IAuditLog audit)
{
    public async Task<Result<TeamDto>> ExecuteAsync(Guid id)
    {
        await using var transaction = await db.BeginTransactionAsync();
        await db.LockTeamAsync(id);
        var team = await db.Teams.SingleOrDefaultAsync(t => t.Id == id);
        if (team is null) return Result<TeamDto>.NotFound();
        if (team.IsArchived != true)
        {
            if (await db.TeamMembers.AnyAsync(m => m.TeamId == id)) return Result<TeamDto>.Conflict(TeamRules.HasMembers);
            team.IsArchived = true;
            audit.Record(new AuditRecord(AuditAreas.Teams, "team.archived", $"Archived team {team.Name}", "Team", id.ToString(), team.Name));
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        return (await TeamRules.LoadAsync(db, await identity.ListUsersAsync(), id)).Single();
    }
}
