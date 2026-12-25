using System.Net;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Common;
using TaskManagement.Application.Teams;
using TaskManagement.Application.Users;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.Teams;

namespace TaskManagement.Api.Tests;

public class TeamTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/admin/teams";

    private static string NewName() => $"Team {Guid.NewGuid().ToString("N")[..10]}";

    private static async Task<TeamDto> CreateAsync(HttpClient pm, string[]? leads = null, string[]? members = null)
    {
        var response = await pm.PostJsonAsync(Url, new { name = NewName(), leadIds = leads ?? [], memberIds = members ?? [] });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsAsync<TeamDto>();
    }

    private static Task<HttpResponseMessage> SaveAsync(HttpClient pm, TeamDto team, string[] members, bool confirm = false) =>
        pm.PutJsonAsync($"{Url}/{team.Id}", new { name = team.Name, leadIds = team.Leads.Select(l => l.Id), memberIds = members, confirm });

    /// <summary>Assignments yesterday, today and tomorrow (Philippine days). Returns today.</summary>
    private async Task<DateOnly> BookAroundTodayAsync(Guid teamId, string userId)
    {
        var today = PhilippineTime.Today(TimeProvider.System);
        await factory.WithDbAsync(async db =>
        {
            foreach (var offset in new[] { -1, 0, 1 })
                db.Assignments.Add(new Assignment { TeamId = teamId, UserId = userId, Date = today.AddDays(offset), CreatedAt = DateTimeOffset.UtcNow, CreatedBy = "test" });
            await db.SaveChangesAsync();
        });
        return today;
    }

    private Task<List<DateOnly>> DaysOfAsync(string userId) =>
        factory.WithDbAsync(db => db.Assignments.Where(a => a.UserId == userId).OrderBy(a => a.Date).Select(a => a.Date).ToListAsync());

    [Fact]
    public async Task A_team_is_created_with_several_leads_and_members_and_recorded()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (lead1, lead2) = (await factory.CreatePersonAsync(Roles.Lead), await factory.CreatePersonAsync(Roles.Lead));
        var member = await factory.CreatePersonAsync();

        var team = await CreateAsync(pm, [lead1.Id, lead2.Id], [member.Id, lead1.Id]);

        Assert.Equal(new[] { lead1.Id, lead2.Id }.Order(), team.Leads.Select(l => l.Id).Order());
        Assert.Equal(new[] { lead1.Id, member.Id }.Order(), team.Members.Select(m => m.Id).Order());
        var joined = await factory.WithDbAsync(db => db.TeamMembers.Where(m => m.UserId == member.Id).Select(m => m.JoinedOn).SingleAsync());
        Assert.Equal(PhilippineTime.Today(TimeProvider.System), joined);
        var entry = await factory.WithDbAsync(db => db.AuditEntries.SingleAsync(a => a.TargetId == team.Id.ToString()));
        Assert.Equal(("Teams", "team.created", $"Added team {team.Name}"), (entry.Area, entry.Action, entry.Summary));
        Assert.Contains(entry.Changes, c => c.Field == "Members" && c.After!.Contains(member.Name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("A")]
    [InlineData("This name is far too long for a team, because it has more than sixty characters")]
    public async Task A_name_has_2_to_60_characters(string? name)
    {
        var pm = await factory.ClientAsync(Roles.PM);

        var errors = await SettingsApi.ErrorsAsync(await pm.PostJsonAsync(Url, new { name }));

        Assert.Equal(["Name must be 2 to 60 characters."], errors["name"]);
    }

    [Fact]
    public async Task Names_are_unique_ignoring_case_and_a_team_can_change_the_case_of_its_own()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var team = await CreateAsync(pm);

        var taken = await SettingsApi.ErrorsAsync(await pm.PostJsonAsync(Url, new { name = team.Name.ToUpperInvariant() }));
        var own = await pm.PutJsonAsync($"{Url}/{team.Id}", new { name = team.Name.ToUpperInvariant() });

        Assert.Equal(["A team with this name already exists."], taken["name"]);
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
    }

    [Fact]
    public async Task Only_active_accounts_that_a_pm_can_see_may_be_chosen()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var inactive = await factory.CreatePersonAsync();
        await factory.WithDbAsync(db => db.Users.Where(u => u.Id == inactive.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.IsActive, false)));
        var superAdmin = await factory.UserIdAsync(ApiFactory.SuperAdminUsername);

        foreach (var id in new[] { "nobody", inactive.Id, superAdmin })
        {
            var errors = await SettingsApi.ErrorsAsync(await pm.PostJsonAsync(Url, new { name = NewName(), leadIds = new[] { id }, memberIds = new[] { id } }));
            Assert.Equal(new[] { "leadIds", "memberIds" }, errors.Keys.Order());
        }
        var people = (await (await pm.GetAsync(Url)).ReadAsAsync<TeamsResponse>()).People;
        Assert.DoesNotContain(people, p => p.Id == inactive.Id || p.Id == superAdmin);
    }

    [Fact]
    public async Task The_list_says_which_team_each_person_is_in()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (inTeam, free) = (await factory.CreatePersonAsync(), await factory.CreatePersonAsync());
        var team = await CreateAsync(pm, members: [inTeam.Id]);

        var people = (await (await pm.GetAsync(Url)).ReadAsAsync<TeamsResponse>()).People;

        Assert.Equal((team.Id, team.Name), (people.Single(p => p.Id == inTeam.Id).TeamId!.Value, people.Single(p => p.Id == inTeam.Id).TeamName));
        Assert.Null(people.Single(p => p.Id == free.Id).TeamId);
    }

    [Fact]
    public async Task Moving_someone_asks_first_then_removes_only_the_days_after_today()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var person = await factory.CreatePersonAsync();
        var (from, to) = (await CreateAsync(pm, members: [person.Id]), await CreateAsync(pm));
        var today = await BookAroundTodayAsync(from.Id, person.Id);

        var question = await (await SaveAsync(pm, to, [person.Id])).ReadConflictAsync();

        Assert.Equal(("This removes 1 later assignment.", true), (question.Title, question.NeedsConfirmation));
        Assert.Equal([today.AddDays(1).ToString("yyyy-MM-dd")], question.Dates);
        Assert.Equal(3, (await DaysOfAsync(person.Id)).Count); // nothing changed yet
        Assert.Equal(from.Id, await factory.WithDbAsync(db => db.TeamMembers.Where(m => m.UserId == person.Id).Select(m => m.TeamId).SingleAsync()));

        var moved = await SaveAsync(pm, to, [person.Id], confirm: true);

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal([person.Id], (await moved.ReadAsAsync<TeamDto>()).Members.Select(m => m.Id));
        Assert.Equal([today.AddDays(-1), today], await DaysOfAsync(person.Id));
        Assert.All(await factory.WithDbAsync(db => db.Assignments.Where(a => a.UserId == person.Id).ToListAsync()), a => Assert.Equal(from.Id, a.TeamId));
        var entry = await factory.WithDbAsync(db => db.AuditEntries.SingleAsync(a => a.TargetId == to.Id.ToString() && a.Action == "team.updated"));
        Assert.Contains(entry.Changes, c => c.Field == "Moved from" && c.After == $"{person.Name} ({from.Name})");
        Assert.Contains(entry.Changes, c => c.Field == "Assignments removed" && c.After!.StartsWith($"{person.Name}: "));
    }

    [Fact]
    public async Task Removing_someone_asks_first_too()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var person = await factory.CreatePersonAsync();
        var team = await CreateAsync(pm, members: [person.Id]);
        var today = await BookAroundTodayAsync(team.Id, person.Id);

        Assert.True((await (await SaveAsync(pm, team, [])).ReadConflictAsync()).NeedsConfirmation);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(pm, team, [], confirm: true)).StatusCode);

        Assert.Equal([today.AddDays(-1), today], await DaysOfAsync(person.Id));
        Assert.False(await factory.WithDbAsync(db => db.TeamMembers.AnyAsync(m => m.UserId == person.Id)));
    }

    [Fact]
    public async Task Deactivating_someone_asks_first_and_keeps_them_in_the_team()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var person = await factory.CreatePersonAsync();
        var team = await CreateAsync(pm, members: [person.Id]);
        var today = await BookAroundTodayAsync(team.Id, person.Id);
        Task<HttpResponseMessage> Deactivate(bool confirm) =>
            pm.PutJsonAsync($"/api/admin/users/{person.Id}", new UpdateUserRequest(person.Name, Roles.Member, false, confirm));

        var question = await (await Deactivate(false)).ReadConflictAsync();
        Assert.Equal((true, 1), (question.NeedsConfirmation, question.Dates.Length));
        Assert.True(await factory.WithDbAsync(db => db.Users.Where(u => u.Id == person.Id).Select(u => u.IsActive).SingleAsync()));

        Assert.Equal(HttpStatusCode.OK, (await Deactivate(true)).StatusCode);

        Assert.Equal([today.AddDays(-1), today], await DaysOfAsync(person.Id));
        var listed = (await (await pm.GetAsync(Url)).ReadAsAsync<TeamsResponse>()).Teams.Single(t => t.Id == team.Id);
        Assert.False(Assert.Single(listed.Members).IsActive);
        // Their row stays, so the team can still be edited around them.
        Assert.Equal(HttpStatusCode.OK, (await pm.PutJsonAsync($"{Url}/{team.Id}", new { name = NewName(), memberIds = new[] { person.Id } })).StatusCode);
        var entry = await factory.WithDbAsync(db => db.AuditEntries.SingleAsync(a => a.TargetId == person.Id && a.Action == "user.updated"));
        Assert.Equal(["Active", "Assignments removed"], entry.Changes.Select(c => c.Field));
    }

    [Fact]
    public async Task A_team_with_members_is_not_archived_and_an_archived_one_is_not_edited_until_restored()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var person = await factory.CreatePersonAsync();
        var team = await CreateAsync(pm, members: [person.Id]);

        var refused = await (await pm.PostAsync($"{Url}/{team.Id}/archive", null)).ReadConflictAsync();
        Assert.Equal(("Move its members to another team first.", false), (refused.Title, refused.NeedsConfirmation));

        await SaveAsync(pm, team, []);
        Assert.True((await (await pm.PostAsync($"{Url}/{team.Id}/archive", null)).ReadAsAsync<TeamDto>()).IsArchived);
        Assert.False((await (await SaveAsync(pm, team, [person.Id])).ReadConflictAsync()).NeedsConfirmation);
        Assert.False((await (await pm.PostAsync($"{Url}/{team.Id}/restore", null)).ReadAsAsync<TeamDto>()).IsArchived);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(pm, team, [person.Id])).StatusCode);

        Assert.Equal(
            ["team.created", "team.updated", "team.archived", "team.restored", "team.updated"],
            await factory.WithDbAsync(db => db.AuditEntries.Where(a => a.TargetId == team.Id.ToString()).OrderBy(a => a.At).Select(a => a.Action).ToListAsync()));
    }

    [Fact]
    public async Task Saving_without_a_change_records_nothing()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var team = await CreateAsync(pm);

        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(pm, team, [])).StatusCode);

        Assert.Equal(1, await factory.WithDbAsync(db => db.AuditEntries.CountAsync(a => a.TargetId == team.Id.ToString())));
    }

    [Fact]
    public async Task Two_teams_taking_the_same_person_at_once_leave_them_in_one()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var person = await factory.CreatePersonAsync();
        var (one, two) = (await CreateAsync(pm), await CreateAsync(pm));

        var results = await Task.WhenAll(SaveAsync(pm, one, [person.Id]), SaveAsync(pm, two, [person.Id]));

        Assert.All(results, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        Assert.Contains(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(1, await factory.WithDbAsync(db => db.TeamMembers.CountAsync(m => m.UserId == person.Id)));
    }

    [Fact]
    public async Task An_unknown_team_is_not_found()
    {
        var pm = await factory.ClientAsync(Roles.PM);

        Assert.Equal(HttpStatusCode.NotFound, (await pm.PutJsonAsync($"{Url}/{Guid.NewGuid()}", new { name = NewName() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await pm.PostAsync($"{Url}/{Guid.NewGuid()}/archive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await pm.PostAsync($"{Url}/{Guid.NewGuid()}/restore", null)).StatusCode);
    }
}
