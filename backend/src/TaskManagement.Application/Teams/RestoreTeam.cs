using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;

namespace TaskManagement.Application.Teams;

/// <summary>Brings an archived team back into use.</summary>
public sealed class RestoreTeam(IAppDbContext db, IIdentityService identity, IAuditLog audit)
{
    public async Task<Result<TeamDto>> ExecuteAsync(Guid id)
    {
        await using var transaction = await db.BeginTransactionAsync();
        await db.LockTeamAsync(id);
        var team = await db.Teams.SingleOrDefaultAsync(t => t.Id == id);
        if (team is null) return Result<TeamDto>.NotFound();
        if (team.IsArchived != false)
        {
            team.IsArchived = false;
            audit.Record(new AuditRecord(AuditAreas.Teams, "team.restored", $"Restored team {team.Name}", "Team", id.ToString(), team.Name));
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        return (await TeamRules.LoadAsync(db, await identity.ListUsersAsync(), id)).Single();
    }
}
