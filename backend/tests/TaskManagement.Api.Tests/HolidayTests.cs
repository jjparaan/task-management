using System.Net;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Holidays;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.Teams;

namespace TaskManagement.Api.Tests;

/// <summary>Each test uses a year of its own, because a date holds one holiday and the class shares a database.</summary>
public class HolidayTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/admin/holidays";

    private static async Task<HolidayDto> CreateAsync(HttpClient pm, string date, string name)
    {
        var response = await pm.PostJsonAsync(Url, new { date, name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsAsync<HolidayDto>();
    }

    private static async Task<List<HolidayDto>> ListAsync(HttpClient pm, int year) =>
        await (await pm.GetAsync($"{Url}?year={year}")).ReadAsAsync<List<HolidayDto>>();

    [Fact]
    public async Task A_holiday_is_added_edited_and_deleted_and_each_step_is_recorded()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var holiday = await CreateAsync(pm, "2030-03-05", "  City day ");
        Assert.Equal((new DateOnly(2030, 3, 5), "City day"), (holiday.Date, holiday.Name));

        Assert.Equal(HttpStatusCode.OK, (await pm.PutJsonAsync($"{Url}/{holiday.Id}", new { date = "2030-03-06", name = "City day" })).StatusCode);
        Assert.Equal(new DateOnly(2030, 3, 6), Assert.Single(await ListAsync(pm, 2030)).Date);
        Assert.Equal(HttpStatusCode.NoContent, (await pm.DeleteAsync($"{Url}/{holiday.Id}")).StatusCode);
        Assert.Empty(await ListAsync(pm, 2030));
        Assert.Equal(HttpStatusCode.NotFound, (await pm.DeleteAsync($"{Url}/{holiday.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await pm.PutJsonAsync($"{Url}/{holiday.Id}", new { date = "2030-03-06", name = "X" })).StatusCode);

        Assert.Equal(["holiday.created", "holiday.updated", "holiday.deleted"],
            await factory.WithDbAsync(db => db.AuditEntries.Where(a => a.TargetId == holiday.Id.ToString()).OrderBy(a => a.At).Select(a => a.Action).ToListAsync()));
    }

    [Theory]
    [InlineData("2030-02-30", "Name", "date")]
    [InlineData("05/03/2030", "Name", "date")]
    [InlineData(null, "Name", "date")]
    [InlineData("1999-12-31", "Name", "date")]
    [InlineData("2031-01-01", "  ", "name")]
    public async Task A_bad_date_or_a_blank_name_is_refused_on_its_field(string? date, string name, string field)
    {
        var pm = await factory.ClientAsync(Roles.PM);

        Assert.Equal([field], (await SettingsApi.ErrorsAsync(await pm.PostJsonAsync(Url, new { date, name }))).Keys);
    }

    [Fact]
    public async Task A_date_holds_one_holiday()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        await CreateAsync(pm, "2032-05-05", "First");
        var second = await CreateAsync(pm, "2032-05-06", "Second");

        var added = await SettingsApi.ErrorsAsync(await pm.PostJsonAsync(Url, new { date = "2032-05-05", name = "Again" }));
        var moved = await SettingsApi.ErrorsAsync(await pm.PutJsonAsync($"{Url}/{second.Id}", new { date = "2032-05-05", name = "Second" }));

        Assert.Equal(["There is already a holiday on this date."], added["date"]);
        Assert.Equal(["There is already a holiday on this date."], moved["date"]);
    }

    [Fact]
    public async Task The_usual_holidays_are_reviewed_then_added_in_one_entry_skipping_dates_already_listed()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        await CreateAsync(pm, "2033-12-25", "Pasko");
        var usual = await (await pm.GetAsync($"{Url}/usual?year=2033")).ReadAsAsync<List<UsualHolidayDto>>();
        Assert.Equal(14, usual.Count);
        Assert.Equal("Christmas Day", Assert.Single(usual, h => h.AlreadyListed).Name);

        var response = await pm.PostJsonAsync($"{Url}/bulk", new { holidays = usual.Select(h => new { date = h.Date.ToString("yyyy-MM-dd"), name = h.Name }) });

        Assert.Equal(new AddedHolidaysDto(13, 1), await response.ReadAsAsync<AddedHolidaysDto>());
        var listed = await ListAsync(pm, 2033);
        Assert.Equal(14, listed.Count);
        Assert.Equal("Pasko", listed.Single(h => h.Date == new DateOnly(2033, 12, 25)).Name);
        var entry = await factory.WithDbAsync(db => db.AuditEntries.SingleAsync(a => a.Summary == "Added 13 holidays"));
        Assert.Equal(13, entry.Changes.Count);
    }

    [Fact]
    public async Task A_bulk_add_with_one_bad_row_adds_nothing()
    {
        var pm = await factory.ClientAsync(Roles.PM);

        var errors = await SettingsApi.ErrorsAsync(await pm.PostJsonAsync($"{Url}/bulk",
            new { holidays = new object?[] { new { date = "2034-01-01", name = "Good" }, new { date = "soon", name = "" }, null } }));
        var empty = await SettingsApi.ErrorsAsync(await pm.PostJsonAsync($"{Url}/bulk", new { }));

        Assert.Equal(["holidays[1].date", "holidays[1].name", "holidays[2].date", "holidays[2].name"], errors.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["holidays"], empty.Keys);
        Assert.Empty(await ListAsync(pm, 2034));
    }

    [Fact]
    public async Task Deleting_a_holiday_leaves_the_assignments_on_that_day()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var person = await factory.CreatePersonAsync();
        var holiday = await CreateAsync(pm, "2035-06-06", "Fiesta");
        await factory.WithDbAsync(async db =>
        {
            var team = new Team { Name = "Fiesta team", NormalizedName = "FIESTA TEAM" };
            db.Teams.Add(team);
            db.Assignments.Add(new Assignment { TeamId = team.Id, UserId = person.Id, Date = holiday.Date, CreatedBy = "test" });
            await db.SaveChangesAsync();
        });

        await pm.DeleteAsync($"{Url}/{holiday.Id}");

        Assert.Equal(1, await factory.WithDbAsync(db => db.Assignments.CountAsync(a => a.UserId == person.Id)));
    }

    [Theory]
    [InlineData("?year=1800")]
    [InlineData("/usual?year=9999")]
    public async Task A_year_out_of_range_is_refused(string query)
    {
        var pm = await factory.ClientAsync(Roles.PM);

        Assert.Equal(["year"], (await SettingsApi.ErrorsAsync(await pm.GetAsync(Url + query))).Keys);
    }
}
