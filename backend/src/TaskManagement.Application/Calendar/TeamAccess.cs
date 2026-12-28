using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Teams;

namespace TaskManagement.Application.Calendar;

/// <summary>A team the caller may open, and whether they may change its calendar.</summary>
public sealed record TeamReach(Team Team, bool CanManage);

/// <summary>
/// The one place that decides which calendars a caller can open and change. With <c>all_teams</c>, every team; otherwise the teams
/// they lead and the one they are in. Managing also needs <c>calendar_manage</c>, and leading the team unless they hold
/// <c>all_teams</c>: a role alone never gives a Lead someone else's team. Archived teams are closed until restored.
/// </summary>
public sealed class TeamAccess(IAppDbContext db, IPermissionStore permissions)
{
    public const string ViewOnly = "You can view this schedule but not change it.";

    /// <summary>Null when the caller may not see the team or it does not exist: answer 404 either way, so neither is revealed.</summary>
    public async Task<TeamReach?> ForAsync(Guid teamId, CurrentUser caller) => (await FindAsync(caller, teamId)).SingleOrDefault();

    public Task<List<TeamReach>> AllAsync(CurrentUser caller) => FindAsync(caller, null);

    private async Task<List<TeamReach>> FindAsync(CurrentUser caller, Guid? only)
    {
        var everyTeam = permissions.Has(caller.Roles, Permissions.AllTeams);
        var manages = permissions.Has(caller.Roles, Permissions.CalendarManage);
        var leads = await db.TeamLeads.Where(l => l.UserId == caller.Id).Select(l => l.TeamId).ToListAsync();
        var teams = await db.Teams.AsNoTracking()
            .Where(t => !t.IsArchived && (only == null || t.Id == only))
            .Where(t => everyTeam || leads.Contains(t.Id) || db.TeamMembers.Any(m => m.TeamId == t.Id && m.UserId == caller.Id))
            .ToListAsync();
        return teams.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Select(t => new TeamReach(t, manages && (everyTeam || leads.Contains(t.Id)))).ToList();
    }
}
