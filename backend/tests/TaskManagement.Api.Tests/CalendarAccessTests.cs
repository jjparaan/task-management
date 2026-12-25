using System.Net;
using TaskManagement.Application.Calendar;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Tests;

/// <summary>Who can open and change which team's calendar, on every calendar route.</summary>
public class CalendarAccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static async Task<HttpStatusCode[]> TryEveryRouteAsync(HttpClient client, Guid team, string member)
    {
        var day = CalendarApi.NextMonth.Iso();
        var url = $"/api/calendar/{team}";
        return
        [
            (await client.GetAsync(url)).StatusCode,
            (await client.PutJsonAsync($"{url}/days/{day}", new { userIds = Array.Empty<string>(), expectedUserIds = Array.Empty<string>() })).StatusCode,
            (await client.PutJsonAsync($"{url}/days", new { days = Array.Empty<object>() })).StatusCode,
            (await client.PostJsonAsync($"{url}/days-off", new { userId = member, from = day })).StatusCode,
            (await client.PostJsonAsync($"{url}/days-off/remove", new { userId = member, dates = new[] { day } })).StatusCode,
            (await client.GetAsync($"{url}/unexpected-leave?userId={member}&from={day}")).StatusCode,
            (await client.PostJsonAsync($"{url}/unexpected-leave", new { userId = member, from = day, covers = Array.Empty<object>() })).StatusCode,
            (await client.PostJsonAsync($"{url}/days-off/remove", new { userId = member, dates = new[] { day } })).StatusCode,
            (await client.PostJsonAsync($"{url}/auto-assign/preview", new { month = day[..7] })).StatusCode,
            (await client.PostJsonAsync($"{url}/auto-assign", new { month = day[..7], fingerprint = "old" })).StatusCode,
            (await client.PostJsonAsync($"{url}/clear", new { month = day[..7], expected = 0 })).StatusCode,
        ];
    }

    private static readonly HttpStatusCode[] Everything =
        [HttpStatusCode.OK, HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.OK];

    /// <summary>The first route is the view; the others are for those who manage.</summary>
    private static HttpStatusCode[] Refused(HttpStatusCode view, HttpStatusCode change) => [view, .. Enumerable.Repeat(change, 10)];

    [Fact]
    public async Task Each_caller_reaches_exactly_their_own_teams()
    {
        var member = await factory.SignedInPersonAsync();
        var lead = await factory.SignedInPersonAsync(Roles.Lead);
        var otherLead = await factory.SignedInPersonAsync(Roles.Lead);
        var otherMember = await factory.SignedInPersonAsync();
        var nobody = await factory.SignedInPersonAsync();
        var team = await factory.CreateTeamAsync([lead.Id], [member.Id]);
        await factory.CreateTeamAsync([otherLead.Id], [otherMember.Id]);
        const HttpStatusCode Ok = HttpStatusCode.OK, Hidden = HttpStatusCode.NotFound, Forbidden = HttpStatusCode.Forbidden;

        Assert.Equal(Everything, await TryEveryRouteAsync(await factory.ClientAsync(Roles.SuperAdmin), team.Id, member.Id));
        Assert.Equal(Everything, await TryEveryRouteAsync(await factory.ClientAsync(Roles.PM), team.Id, member.Id));
        Assert.Equal(Everything, await TryEveryRouteAsync(lead.Client, team.Id, member.Id));
        Assert.Equal(Refused(Ok, Forbidden), await TryEveryRouteAsync(member.Client, team.Id, member.Id));
        Assert.Equal(Refused(Hidden, Hidden), await TryEveryRouteAsync(otherLead.Client, team.Id, member.Id));
        Assert.Equal(Refused(Hidden, Forbidden), await TryEveryRouteAsync(otherMember.Client, team.Id, member.Id));
        Assert.Equal(Refused(Hidden, Forbidden), await TryEveryRouteAsync(nobody.Client, team.Id, member.Id));
        Assert.Equal(Refused(HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), await TryEveryRouteAsync(factory.CreateClient(), team.Id, member.Id));
    }

    [Fact]
    public async Task A_lead_who_is_only_a_member_of_a_team_can_view_it_but_not_change_it()
    {
        var lead = await factory.SignedInPersonAsync(Roles.Lead);
        var team = await factory.CreateTeamAsync(members: [lead.Id]);

        Assert.Equal(Refused(HttpStatusCode.OK, HttpStatusCode.Forbidden), await TryEveryRouteAsync(lead.Client, team.Id, lead.Id));
        Assert.False((await lead.Client.CalendarAsync(team.Id, CalendarApi.NextMonth)).CanManage);
    }

    [Fact]
    public async Task Seeing_every_team_does_not_let_a_role_change_them()
    {
        var viewer = await factory.ClientAsync(await factory.CreateCustomRoleAsync(null, Permissions.CalendarView, Permissions.AllTeams));
        var person = await factory.CreatePersonAsync();
        var team = await factory.CreateTeamAsync(members: [person.Id]);

        Assert.Equal(Refused(HttpStatusCode.OK, HttpStatusCode.Forbidden), await TryEveryRouteAsync(viewer, team.Id, person.Id));
    }

    [Fact]
    public async Task The_team_list_holds_what_the_caller_can_open_and_marks_their_own()
    {
        var lead = await factory.SignedInPersonAsync(Roles.Lead);
        var led = await factory.CreateTeamAsync([lead.Id]);
        var joined = await factory.CreateTeamAsync(members: [lead.Id]);
        var other = await factory.CreateTeamAsync();
        static async Task<List<CalendarTeamDto>> Teams(HttpClient client) =>
            await (await client.GetAsync("/api/calendar/teams")).ReadAsAsync<List<CalendarTeamDto>>();

        var theirs = await Teams(lead.Client);
        Assert.Equal(new[] { (led.Id, true, true), (joined.Id, false, true) }.Order(), theirs.Select(t => (t.Id, t.CanManage, t.IsMine)).Order());

        var all = await Teams(await factory.ClientAsync(Roles.PM));
        Assert.All(new[] { led, joined, other }, team => Assert.Contains(all, t => t.Id == team.Id && t is { CanManage: true, IsMine: false }));
    }

    [Fact]
    public async Task An_archived_or_unknown_team_is_not_found_even_for_a_pm()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var person = await factory.CreatePersonAsync();
        var team = await factory.CreateTeamAsync();
        await pm.PostAsync($"/api/admin/teams/{team.Id}/archive", null);

        Assert.All(await TryEveryRouteAsync(pm, team.Id, person.Id), status => Assert.Equal(HttpStatusCode.NotFound, status));
        Assert.All(await TryEveryRouteAsync(pm, Guid.NewGuid(), person.Id), status => Assert.Equal(HttpStatusCode.NotFound, status));
        Assert.DoesNotContain(await (await pm.GetAsync("/api/calendar/teams")).ReadAsAsync<List<CalendarTeamDto>>(), t => t.Id == team.Id);
    }
}
