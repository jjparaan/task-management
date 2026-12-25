using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Teams;

/// <summary>Every team with its people, and the active accounts that can be chosen. Archived teams come last.</summary>
public sealed class ListTeams(IAppDbContext db, IIdentityService identity)
{
    public async Task<Result<TeamsResponse>> ExecuteAsync()
    {
        var accounts = await identity.ListUsersAsync();
        var teams = await TeamRules.LoadAsync(db, accounts);
        var teamNames = teams.ToDictionary(t => t.Id, t => t.Name);
        var membership = await db.TeamMembers.AsNoTracking().ToDictionaryAsync(m => m.UserId, m => m.TeamId);

        var people = accounts.Where(a => a.IsActive && TeamRules.CanBeInATeam(a))
            .Select(a => membership.TryGetValue(a.Id, out var teamId)
                ? new PersonOptionDto(a.Id, TeamRules.DisplayName(a), a.Username, teamId, teamNames.GetValueOrDefault(teamId))
                : new PersonOptionDto(a.Id, TeamRules.DisplayName(a), a.Username, null, null))
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Username, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new TeamsResponse(teams, people);
    }
}
