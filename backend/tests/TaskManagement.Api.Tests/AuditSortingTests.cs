using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Tests;

/// <summary>The <c>sort</c>, <c>dir</c> and page-size rules of the audit log, the one list the server pages.</summary>
public class AuditSortingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/admin/audit";
    private static readonly DateTimeOffset Day = new(2026, 11, 2, 4, 0, 0, TimeSpan.Zero);

    /// <summary>The list as one string of single-letter labels, read page by page (two a page) so the order must hold over the whole result.</summary>
    private static async Task<string> OrderAsync(HttpClient client, string url)
    {
        var labels = new List<string>();
        for (var page = 1; ; page++)
        {
            var result = await (await client.GetAsync($"{url}&page={page}&pageSize=2")).ReadAsAsync<PagedResult<AuditEntryDto>>();
            labels.AddRange(result.Items.Select(a => a.Summary[..1].ToUpperInvariant()));
            if (result.Items.Count == 0 || labels.Count >= result.Total) return string.Concat(labels);
        }
    }

    [Fact]
    public async Task An_unknown_column_or_direction_is_refused()
    {
        var pm = await factory.ClientAsync(Roles.PM);

        Assert.Equal(["sort"], (await SettingsApi.ErrorsAsync(await pm.GetAsync($"{Url}?sort=ipAddress"))).Keys);
        Assert.Equal(["dir"], (await SettingsApi.ErrorsAsync(await pm.GetAsync($"{Url}?dir=up"))).Keys);
    }

    [Fact]
    public async Task Entries_sort_by_each_column()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var key = "k" + Guid.NewGuid().ToString("N");
        AuditEntry Entry(string summary, int minute, string area, string? actor) => new()
        {
            At = Day.AddMinutes(minute), Area = area, Action = "test", Summary = $"{summary} {key}", ActorName = actor,
        };
        await factory.WithDbAsync(async db =>
        {
            db.AuditEntries.AddRange(
                Entry("b", 1, AuditAreas.Users, "ana"),
                Entry("C", 2, AuditAreas.Teams, null),
                Entry("A", 3, AuditAreas.Teams, "Ben"));
            await db.SaveChangesAsync();
        });
        Task<string> Order(string query) => OrderAsync(pm, $"{Url}?search={key}{query}");

        Assert.Equal("ACB", await Order(""));
        Assert.Equal("BCA", await Order("&sort=at&dir=asc"));
        Assert.Equal("ACB", await Order("&sort=at&dir=desc"));
        Assert.Equal("ACB", await Order("&sort=area"));
        Assert.Equal("BAC", await Order("&sort=area&dir=desc")); // equal areas stay newest first
        Assert.Equal("ABC", await Order("&sort=details"));
        Assert.Equal("CBA", await Order("&sort=details&dir=desc"));
        Assert.Equal("BAC", await Order("&sort=by"));
        Assert.Equal("ABC", await Order("&sort=by&dir=desc")); // nobody known is last either way
    }

    [Fact]
    public async Task The_page_size_comes_from_the_setting_unless_the_request_gives_one()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        await using var one = await SettingsApi.OverrideAsync(superAdmin, "audit_page_size", "1");
        await factory.ClientAsync(Roles.PM); // another sign-in, so there are at least two entries

        var byDefault = await (await superAdmin.GetAsync(Url)).ReadAsAsync<PagedResult<AuditEntryDto>>();
        var asked = await (await superAdmin.GetAsync($"{Url}?pageSize=2")).ReadAsAsync<PagedResult<AuditEntryDto>>();

        Assert.Equal((1, 1), (byDefault.PageSize, byDefault.Items.Count));
        Assert.Equal((2, 2), (asked.PageSize, asked.Items.Count));
    }
}
