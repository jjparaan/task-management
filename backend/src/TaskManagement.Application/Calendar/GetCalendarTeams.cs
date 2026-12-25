using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Calendar;

/// <summary>The teams whose calendar the caller may open, by name.</summary>
public sealed class GetCalendarTeams(IAppDbContext db, TeamAccess access)
{
    public async Task<Result<List<CalendarTeamDto>>> ExecuteAsync(CurrentUser caller)
    {
        var mine = await db.TeamMembers.Where(m => m.UserId == caller.Id).Select(m => m.TeamId)
            .Union(db.TeamLeads.Where(l => l.UserId == caller.Id).Select(l => l.TeamId)).ToListAsync();
        return (await access.AllAsync(caller)).Select(r => new CalendarTeamDto(r.Team.Id, r.Team.Name, r.CanManage, mine.Contains(r.Team.Id))).ToList();
    }
}
