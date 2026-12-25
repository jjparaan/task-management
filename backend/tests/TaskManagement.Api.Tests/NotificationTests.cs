using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Calendar;
using TaskManagement.Application.Notifications;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.Settings;

namespace TaskManagement.Api.Tests;

public class NotificationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/notifications";
    private static string ThisMonth => $"{CalendarApi.Today:yyyy-MM}";
    private static string NextMonth => $"{CalendarApi.NextMonth:yyyy-MM}";

    private static async Task<NotificationsDto> BellAsync(HttpClient client) => await (await client.GetAsync(Url)).ReadAsAsync<NotificationsDto>();
    private static async Task<string[]> MonthsAsync(HttpClient client) => (await BellAsync(client)).Items.Select(i => i.Month).ToArray();

    /// <summary>31 days is always enough to reach next month, whatever day the tests run.</summary>
    private async Task<IAsyncDisposable> WarnAsync(int days) =>
        await SettingsApi.OverrideAsync(await factory.ClientAsync(Roles.SuperAdmin), SettingNames.EmptyMonthDays, days.ToString());

    /// <summary>A lead with one team of one member, whose current month is not empty.</summary>
    private async Task<(HttpClient Client, string LeadId, Guid Team, string Member)> LedTeamAsync()
    {
        var (client, id) = await factory.SignedInPersonAsync(Roles.Lead);
        var member = await factory.CreatePersonAsync();
        var team = await factory.CreateTeamAsync([id], [member.Id]);
        await factory.AssignAsync(team.Id, member.Id, AssignmentSource.Manual, CalendarApi.Today);
        return (client, id, team.Id, member.Id);
    }

    [Theory]
    [InlineData(2026, 12, 24, 7, "2026-12")]
    [InlineData(2026, 12, 25, 7, "2026-12,2027-01")]
    [InlineData(2026, 12, 30, 1, "2026-12")]
    [InlineData(2026, 12, 31, 1, "2026-12,2027-01")]
    [InlineData(2026, 12, 31, 0, "2026-12")]
    [InlineData(2027, 1, 1, 0, "2027-01")]
    [InlineData(2026, 12, 25, 38, "2026-12,2027-01,2027-02")]
    public async Task A_month_is_listed_from_that_many_days_before_it_starts(int year, int month, int day, int days, string expected)
    {
        var (_, leadId, team, _) = await LedTeamAsync();
        await factory.WithDbAsync(db => db.Assignments.Where(a => a.TeamId == team).ExecuteDeleteAsync());
        await using var warn = await WarnAsync(days);
        using var scope = factory.Services.CreateScope();
        var get = scope.ServiceProvider;
        // Just after midnight in the Philippines, when it is still the day before in UTC.
        var feed = new NotificationFeed(get.GetRequiredService<IAppDbContext>(), get.GetRequiredService<TeamAccess>(), get.GetRequiredService<ISystemSettings>(),
            new FixedClock(new DateTimeOffset(year, month, day, 0, 30, 0, TimeSpan.FromHours(8))));

        var live = await feed.LiveAsync(await feed.TeamsAsync(new CurrentUser(leadId, null, null, [Roles.Lead])));

        Assert.Equal(expected.Split(','), live.Select(m => $"{m.Month:yyyy-MM}"));
    }

    [Fact]
    public async Task One_assigned_day_is_enough_and_months_that_cannot_be_planned_yet_are_not_listed()
    {
        await using var warn = await WarnAsync(365);
        await using var ahead = await SettingsApi.OverrideAsync(await factory.ClientAsync(Roles.SuperAdmin), SettingNames.MaxMonthsAhead, "1");
        var (lead, _, team, member) = await LedTeamAsync();
        Assert.Equal([NextMonth], await MonthsAsync(lead));

        await factory.AssignAsync(team, member, AssignmentSource.Auto, CalendarApi.NextMonth.AddMonths(1).AddDays(-1));

        Assert.Empty(await MonthsAsync(lead));
    }

    [Fact]
    public async Task Each_caller_hears_only_about_teams_they_can_change()
    {
        await using var warn = await WarnAsync(31);
        var (lead, leadId, team, _) = await LedTeamAsync();
        var joined = await factory.CreateTeamAsync(members: [leadId]);
        var noMembers = await factory.CreateTeamAsync([leadId]);
        var pm = await factory.ClientAsync(Roles.PM);

        var bell = await BellAsync(lead);
        Assert.Equal((team, NextMonth, false), (Assert.Single(bell.Items).TeamId, bell.Items[0].Month, bell.Items[0].Read));
        Assert.Equal((1, 1), (bell.UnreadCount, bell.TotalCount));

        var all = (await BellAsync(pm)).Items.Select(i => (i.TeamId, i.Month)).ToList();
        Assert.Contains((team, NextMonth), all);
        Assert.Contains((joined.Id, ThisMonth), all);
        Assert.DoesNotContain(all, i => i.TeamId == noMembers.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await factory.ClientAsync(Roles.Member)).GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Reading_is_personal_keeps_its_first_time_and_hides_the_item_after_the_hours_in_System_Config()
    {
        await using var warn = await WarnAsync(31);
        var (lead, leadId, team, _) = await LedTeamAsync();
        var pm = await factory.ClientAsync(Roles.PM);
        Task<HttpResponseMessage> ReadAsync() => lead.PostJsonAsync($"{Url}/read", new { teamId = team, month = NextMonth });

        Assert.Equal(HttpStatusCode.NoContent, (await ReadAsync()).StatusCode);

        var bell = await BellAsync(lead);
        Assert.True(Assert.Single(bell.Items).Read);
        Assert.Equal((0, 1), (bell.UnreadCount, bell.TotalCount));
        Assert.False((await BellAsync(pm)).Items.Single(i => i.TeamId == team && i.Month == NextMonth).Read);

        await SetReadAtAsync(leadId, DateTimeOffset.UtcNow.AddHours(-47));
        await ReadAsync();
        Assert.Single((await BellAsync(lead)).Items);
        await SetReadAtAsync(leadId, DateTimeOffset.UtcNow.AddHours(-49));
        await ReadAsync();
        Assert.Equal(0, (await BellAsync(lead)).TotalCount);
    }

    private Task SetReadAtAsync(string userId, DateTimeOffset at) =>
        factory.WithDbAsync(db => db.NotificationReads.Where(r => r.UserId == userId).ExecuteUpdateAsync(s => s.SetProperty(r => r.ReadAt, at)));

    [Fact]
    public async Task A_month_that_was_filled_and_is_empty_again_is_unread_again()
    {
        await using var warn = await WarnAsync(31);
        var (lead, _, team, member) = await LedTeamAsync();
        await lead.PostJsonAsync($"{Url}/read", new { teamId = team, month = NextMonth });
        await lead.SetDayAsync(team, CalendarApi.NextMonth, [member]);
        Assert.Empty((await BellAsync(lead)).Items);

        await lead.SetDayAsync(team, CalendarApi.NextMonth, [], [member]);

        Assert.False(Assert.Single((await BellAsync(lead)).Items).Read);
    }

    [Fact]
    public async Task Mark_all_reads_everything_of_the_caller_even_twice_at_once()
    {
        await using var warn = await WarnAsync(62);
        var (lead, _, _, _) = await LedTeamAsync();
        Assert.InRange((await BellAsync(lead)).UnreadCount, 2, 3);

        var both = await Task.WhenAll(lead.PostAsync($"{Url}/read-all", null), lead.PostAsync($"{Url}/read-all", null));

        Assert.All(both, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Equal(0, (await BellAsync(lead)).UnreadCount);
    }

    [Fact]
    public async Task Only_a_listed_month_can_be_read()
    {
        await using var warn = await WarnAsync(31);
        var (lead, leadId, team, _) = await LedTeamAsync();
        var other = await LedTeamAsync();

        Assert.Equal(["month"], (await SettingsApi.ErrorsAsync(await lead.PostJsonAsync($"{Url}/read", new { teamId = team, month = "soon" }))).Keys);
        await lead.PostJsonAsync($"{Url}/read", new { teamId = team, month = ThisMonth });
        await lead.PostJsonAsync($"{Url}/read", new { teamId = other.Team, month = NextMonth });

        Assert.Equal(0, await factory.WithDbAsync(db => db.NotificationReads.CountAsync(r => r.UserId == leadId)));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}
