using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Api.Tests;

public class CalendarReadTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static DateOnly First => CalendarApi.NextMonth;

    [Fact]
    public async Task A_month_has_every_day_with_its_people_holiday_and_totals()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (team, name, people) = await factory.TeamOfAsync(2);
        var weekday = Enumerable.Range(0, 7).Select(First.AddDays).First(d => !AutoAssignPlanner.IsWeekend(d) && !AutoAssignPlanner.IsWeekend(d.AddDays(1)));
        var saturday = Enumerable.Range(0, 7).Select(First.AddDays).Single(d => d.DayOfWeek == DayOfWeek.Saturday);
        await factory.WithDbAsync(async db =>
        {
            db.Holidays.Add(new Holiday { Date = weekday, Name = "Town fiesta" });
            await db.SaveChangesAsync();
        });
        await factory.AssignAsync(team, people[0].Id, AssignmentSource.Manual, weekday, weekday.AddDays(1), saturday);
        await factory.AssignAsync(team, people[1].Id, AssignmentSource.Auto, weekday);

        var calendar = await pm.CalendarAsync(team, First);

        Assert.Equal((name, First.ToString("yyyy-MM"), CalendarApi.Today, true, 2), (calendar.TeamName, calendar.Month, calendar.Today, calendar.CanManage, calendar.MembersPerDay));
        Assert.Equal(DateTime.DaysInMonth(First.Year, First.Month), calendar.Days.Count);
        Assert.All(calendar.Days, d => Assert.Equal(AutoAssignPlanner.IsWeekend(d.Date), d.IsWeekend));
        var day = calendar.Days.Single(d => d.Date == weekday);
        Assert.Equal("Town fiesta", day.Holiday);
        Assert.Equal(people.Select(p => p.Name).Order(StringComparer.OrdinalIgnoreCase), day.People.Select(p => p.Name));
        Assert.Equal(AssignmentSource.Auto, day.People.Single(p => p.UserId == people[1].Id).Source);
        var first = calendar.Members.Single(m => m.UserId == people[0].Id);
        Assert.Equal((3, 2, true), (first.Days, first.SpecialDays, first.CanAssign)); // the holiday and the Saturday
    }

    [Fact]
    public async Task Only_those_who_manage_the_team_see_days_off()
    {
        var member = await factory.SignedInPersonAsync();
        var lead = await factory.SignedInPersonAsync(Roles.Lead);
        var team = await factory.CreateTeamAsync([lead.Id], [member.Id]);
        await lead.Client.PostJsonAsync($"/api/calendar/{team.Id}/days-off", new { userId = member.Id, from = First.Iso() });

        Assert.Equal([member.Id], (await lead.Client.CalendarAsync(team.Id, First)).Days[0].DaysOff!);
        Assert.All((await member.Client.CalendarAsync(team.Id, First)).Days, d => Assert.Null(d.DaysOff));
    }

    [Fact]
    public async Task Someone_who_left_the_team_is_listed_only_for_months_they_worked_and_cannot_be_assigned()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var person = await factory.CreatePersonAsync();
        var team = await factory.CreateTeamAsync();
        await factory.AssignAsync(team.Id, person.Id, AssignmentSource.Manual, First.AddMonths(-2));

        var worked = Assert.Single((await pm.CalendarAsync(team.Id, First.AddMonths(-2))).Members);
        Assert.Equal((person.Name, false, 1), (worked.Name, worked.CanAssign, worked.Days));
        Assert.Empty((await pm.CalendarAsync(team.Id, First)).Members);
    }

    [Fact]
    public async Task No_month_means_this_one_and_a_bad_one_is_refused()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var team = await factory.CreateTeamAsync();

        Assert.Equal(CalendarApi.Today.ToString("yyyy-MM"), (await (await pm.GetAsync($"/api/calendar/{team.Id}")).ReadAsAsync<Application.Calendar.CalendarDto>()).Month);
        foreach (var month in new[] { "2027-13", "soon", "0001-01", "9999-12" })
            Assert.Equal(["month"], (await SettingsApi.ErrorsAsync(await pm.GetAsync($"/api/calendar/{team.Id}?month={month}"))).Keys);
    }
}
