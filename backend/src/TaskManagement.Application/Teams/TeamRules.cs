using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Calendar;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Teams;

namespace TaskManagement.Application.Teams;

/// <summary>What creating and editing a team share: the rules, the locks and moving people between teams.</summary>
internal static class TeamRules
{
    public const string NameTaken = "A team with this name already exists.";
    public const string UnknownPerson = "Someone chosen no longer has an active account. Refresh the page and choose again.";
    public const string LostRace = "Someone else changed these teams at the same moment. Refresh the page and try again.";
    public const string Archived = "This team is archived. Restore it first.";
    public const string HasMembers = "Move its members to another team first.";

    /// <summary>SuperAdmin accounts are never in a team: the PMs who manage teams cannot see that they exist.</summary>
    public static bool CanBeInATeam(UserAccount user) => !user.Roles.Contains(Roles.SuperAdmin);

    public static string DisplayName(UserAccount user) => user.FullName.Length > 0 ? user.FullName : user.Username;

    public static async Task<List<TeamDto>> LoadAsync(IAppDbContext db, IReadOnlyList<UserAccount> accounts, Guid? only = null)
    {
        var teams = await db.Teams.AsNoTracking().Where(t => only == null || t.Id == only).ToListAsync();
        var leads = (await db.TeamLeads.AsNoTracking().Where(l => only == null || l.TeamId == only).ToListAsync()).ToLookup(l => l.TeamId, l => l.UserId);
        var members = (await db.TeamMembers.AsNoTracking().Where(m => only == null || m.TeamId == only).ToListAsync()).ToLookup(m => m.TeamId, m => m.UserId);
        var byId = accounts.ToDictionary(a => a.Id);

        List<PersonDto> People(IEnumerable<string> ids) => ids.Where(byId.ContainsKey)
            .Select(id => new PersonDto(id, DisplayName(byId[id]), byId[id].IsActive))
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Id, StringComparer.Ordinal).ToList();

        return teams.OrderBy(t => t.IsArchived).ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Select(t => new TeamDto(t.Id, t.Name, t.IsArchived, People(leads[t.Id]), People(members[t.Id]))).ToList();
    }

    /// <summary>Creates the team (<paramref name="id"/> null) or edits it, all in one transaction.</summary>
    public static async Task<Result<TeamDto>> SaveAsync(
        Guid? id, SaveTeamRequest request, IAppDbContext db, IIdentityService identity, FutureAssignments future, IAuditLog audit, TimeProvider clock)
    {
        var errors = new ValidationErrors();
        var name = request.Name?.Trim() ?? "";
        if (name.Length is < 2 or > 60) errors.Add("name", "Name must be 2 to 60 characters.");
        var leadIds = (request.LeadIds ?? []).Distinct().ToHashSet();
        var memberIds = (request.MemberIds ?? []).Distinct().ToHashSet();
        var accounts = await identity.ListUsersAsync();
        var byId = accounts.ToDictionary(a => a.Id);
        string NameOf(string userId) => byId.TryGetValue(userId, out var user) ? DisplayName(user) : userId;
        string Names(IEnumerable<string> ids) => string.Join(", ", ids.Select(NameOf).Order(StringComparer.OrdinalIgnoreCase));

        await using var transaction = await db.BeginTransactionAsync();

        // Every team that can lose or gain someone is locked, in id order, before anything is decided.
        var locked = await db.TeamMembers.Where(m => memberIds.Contains(m.UserId)).Select(m => m.TeamId).Distinct().ToListAsync();
        if (id is { } own) locked.Add(own);
        locked = locked.Distinct().Order().ToList();
        foreach (var teamId in locked) await db.LockTeamAsync(teamId);

        var team = id is null ? new Team { CreatedAt = clock.GetUtcNow() } : await db.Teams.SingleOrDefaultAsync(t => t.Id == id);
        if (team is null) return Result<TeamDto>.NotFound();
        if (team.IsArchived) return Result<TeamDto>.Conflict(Archived);

        var leadsNow = await db.TeamLeads.Where(l => l.TeamId == team.Id).ToListAsync();
        var membersNow = await db.TeamMembers.Where(m => m.TeamId == team.Id).ToListAsync();
        var elsewhere = await db.TeamMembers.Where(m => memberIds.Contains(m.UserId) && m.TeamId != team.Id).ToListAsync();
        if (elsewhere.Any(m => !locked.Contains(m.TeamId))) return Result<TeamDto>.Conflict(LostRace);

        // Someone whose account was switched off may stay where they are, but only active accounts can be added.
        bool CanAdd(string userId) => byId.TryGetValue(userId, out var user) && user.IsActive && CanBeInATeam(user);
        if (leadIds.Except(leadsNow.Select(l => l.UserId)).Any(userId => !CanAdd(userId))) errors.Add("leadIds", UnknownPerson);
        if (memberIds.Except(membersNow.Select(m => m.UserId)).Any(userId => !CanAdd(userId))) errors.Add("memberIds", UnknownPerson);

        var normalized = Team.Normalize(name);
        if (await db.Teams.AnyAsync(t => t.NormalizedName == normalized && t.Id != team.Id)) errors.Add("name", NameTaken);
        if (errors.Any) return errors;

        var leaving = membersNow.Where(m => !memberIds.Contains(m.UserId)).ToList();
        var removed = await future.FindAsync(leaving.Concat(elsewhere).Select(m => m.UserId).ToList());
        if (removed.Count > 0 && !request.Confirm) return FutureAssignments.Confirmation<TeamDto>(removed);

        var otherTeamIds = elsewhere.Select(m => m.TeamId).Distinct().ToList();
        var otherTeams = await db.Teams.Where(t => otherTeamIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name);
        var changes = new ChangeSet()
            .Add("Name", id is null ? null : team.Name, name)
            .Add("Leads", Blank(Names(leadsNow.Select(l => l.UserId))), Blank(Names(leadIds)))
            .Add("Members", Blank(Names(membersNow.Select(m => m.UserId))), Blank(Names(memberIds)))
            .Add("Moved from", null, Blank(string.Join(", ", elsewhere.Select(m => $"{NameOf(m.UserId)} ({otherTeams[m.TeamId]})").Order(StringComparer.OrdinalIgnoreCase))))
            .Add("Assignments removed", null, Blank(FutureAssignments.Describe(removed, NameOf)));

        if (changes.Any)
        {
            var today = PhilippineTime.Today(clock);
            team.Name = name;
            team.NormalizedName = normalized;
            if (id is null) db.Teams.Add(team);
            db.TeamLeads.RemoveRange(leadsNow.Where(l => !leadIds.Contains(l.UserId)));
            db.TeamLeads.AddRange(leadIds.Except(leadsNow.Select(l => l.UserId)).Select(userId => new TeamLead { TeamId = team.Id, UserId = userId }));
            db.TeamMembers.RemoveRange(leaving);
            foreach (var member in elsewhere) (member.TeamId, member.JoinedOn) = (team.Id, today);
            db.TeamMembers.AddRange(memberIds.Except(membersNow.Concat(elsewhere).Select(m => m.UserId))
                .Select(userId => new TeamMember { TeamId = team.Id, UserId = userId, JoinedOn = today }));
            future.Remove(removed);
            audit.Record(new AuditRecord(
                AuditAreas.Teams, id is null ? "team.created" : "team.updated", $"{(id is null ? "Added" : "Edited")} team {name}",
                "Team", team.Id.ToString(), name, changes.ToList()));
            try
            {
                await db.SaveChangesAsync();
            }
            catch (Exception ex) when (DbErrors.IsLostRace(ex))
            {
                return Result<TeamDto>.Conflict(LostRace);
            }
            await transaction.CommitAsync();
        }
        return (await LoadAsync(db, accounts, team.Id)).Single();
    }

    private static string? Blank(string text) => text.Length == 0 ? null : text;
}
