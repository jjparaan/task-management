using System.Net;
using System.Text.Json;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Api.Tests;

/// <summary>The audit log's read side: the list with its filters, the filter options, and who may call them.</summary>
public class AuditReadTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/admin/audit";

    private sealed record AuditPage(List<Row> Items, int Total, int Page, int PageSize);

    private sealed record Row(
        Guid Id, DateTimeOffset At, string? ActorId, string? ActorName, string Area, string Action, string Summary,
        string? TargetType, string? TargetId, string? TargetLabel, List<AuditChange> Changes, string? Username, string? IpAddress);

    private sealed record Actor(string Id, string Name, string[] Roles);

    private sealed record Filters(List<Actor> Actors, List<string> Roles, List<string> Areas);

    /// <summary>A token no other test uses, so a test can narrow the class's shared database to its own entries.</summary>
    private static string Token() => "t" + Guid.NewGuid().ToString("N");

    private static AuditEntry Entry(
        DateTimeOffset at, string actorId, string actorName = "Olive PM", string area = AuditAreas.Teams, string summary = "Edited product X",
        string? label = null) =>
        new()
        {
            At = at.ToUniversalTime(),
            ActorId = actorId,
            ActorName = actorName,
            Area = area,
            Action = "product.updated",
            Summary = summary,
            TargetType = "Product",
            TargetId = "p1",
            TargetLabel = label,
        };

    private Task AddAsync(params AuditEntry[] entries) =>
        factory.WithDbAsync(async db =>
        {
            db.AuditEntries.AddRange(entries);
            await db.SaveChangesAsync();
        });

    private static async Task<AuditPage> ListAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"{Url}?{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsAsync<AuditPage>();
    }


    /// <summary>Creates an account with <paramref name="role"/> and returns its id.</summary>
    private async Task<string> UserIdAsync(string role)
    {
        var username = await factory.CreateUserAsync(role);
        return await factory.WithDbAsync(db => db.Users.Where(u => u.UserName == username).Select(u => u.Id).SingleAsync());
    }

    private async Task<HttpClient> PmClientAsync() => await factory.ClientAsync(Roles.PM);

    private static async Task<string[]> ErrorsAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray().Select(e => e.GetString()!).ToArray();
    }

    // ---- order, paging, shape ----

    [Fact]
    public async Task Entries_come_newest_first_with_a_total_and_pages()
    {
        var actor = Token();
        var t0 = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        var entries = Enumerable.Range(0, 5).Select(i => Entry(t0.AddMinutes(i), actor, summary: $"Edit {i}")).ToArray();
        await AddAsync(entries);
        var pm = await PmClientAsync();

        var first = await ListAsync(pm, $"actorId={actor}&pageSize=2");
        var second = await ListAsync(pm, $"actorId={actor}&pageSize=2&page=2");
        var last = await ListAsync(pm, $"actorId={actor}&pageSize=2&page=3");

        Assert.Equal(5, first.Total);
        Assert.Equal((1, 2), (first.Page, first.PageSize));
        Assert.Equal(["Edit 4", "Edit 3"], first.Items.Select(i => i.Summary));
        Assert.Equal(["Edit 2", "Edit 1"], second.Items.Select(i => i.Summary));
        Assert.Equal(["Edit 0"], last.Items.Select(i => i.Summary));
    }

    [Fact]
    public async Task Entries_at_the_same_instant_are_ordered_by_id_descending()
    {
        var actor = Token();
        var at = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        var entries = Enumerable.Range(0, 4).Select(_ => Entry(at, actor)).ToArray();
        await AddAsync(entries);

        var page = await ListAsync(await PmClientAsync(), $"actorId={actor}");

        Assert.Equal(entries.Select(e => e.Id).OrderDescending(), page.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task An_entry_is_returned_with_all_its_fields()
    {
        var actor = Token();
        var entry = Entry(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero), actor, "Sam Lead", AuditAreas.SignIn, "Signed in", label: "lbl");
        entry.Changes = [new AuditChange("Price", "10.00", "12.50")];
        entry.Username = "sam";
        entry.IpAddress = "203.0.113.5";
        await AddAsync(entry);

        var row = Assert.Single((await ListAsync(await PmClientAsync(), $"actorId={actor}")).Items);

        Assert.Equal(entry.Id, row.Id);
        Assert.Equal(entry.At, row.At);
        Assert.Equal((actor, "Sam Lead", "SignIn", "product.updated", "Signed in"), (row.ActorId, row.ActorName, row.Area, row.Action, row.Summary));
        Assert.Equal(("Product", "p1", "lbl"), (row.TargetType, row.TargetId, row.TargetLabel));
        Assert.Equal([new AuditChange("Price", "10.00", "12.50")], row.Changes);
        Assert.Equal(("sam", "203.0.113.5"), (row.Username, row.IpAddress));
    }

    [Fact]
    public async Task Page_size_is_capped_at_100_and_raised_to_1_and_defaults_to_25()
    {
        var actor = Token();
        var t0 = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        await AddAsync(Enumerable.Range(0, 105).Select(i => Entry(t0.AddSeconds(i), actor)).ToArray());
        var pm = await PmClientAsync();

        Assert.Equal(100, (await ListAsync(pm, $"actorId={actor}&pageSize=500")).Items.Count);
        Assert.Single((await ListAsync(pm, $"actorId={actor}&pageSize=0")).Items);
        var defaulted = await ListAsync(pm, $"actorId={actor}");
        Assert.Equal(25, defaulted.Items.Count);
        Assert.Equal(25, defaulted.PageSize);
        Assert.Equal(105, defaulted.Total);
    }

    // ---- filters ----

    [Fact]
    public async Task The_actor_filter_matches_the_id_exactly()
    {
        var a = Token();
        var b = a + "x";
        var at = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        await AddAsync(Entry(at, a, summary: "by a"), Entry(at, b, summary: "by b"));

        var page = await ListAsync(await PmClientAsync(), $"actorId={a}");

        Assert.Equal(["by a"], page.Items.Select(i => i.Summary));
    }

    [Fact]
    public async Task The_area_filter_keeps_one_area_and_ignores_case()
    {
        var actor = Token();
        var at = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        await AddAsync(Entry(at, actor, area: AuditAreas.Calendar, summary: "day"), Entry(at, actor, area: AuditAreas.Teams, summary: "team"));
        var pm = await PmClientAsync();

        Assert.Equal(["day"], (await ListAsync(pm, $"actorId={actor}&area=Calendar")).Items.Select(i => i.Summary));
        Assert.Equal(["team"], (await ListAsync(pm, $"actorId={actor}&area=teams")).Items.Select(i => i.Summary));
    }

    [Fact]
    public async Task Dates_are_philippine_days_and_inclusive()
    {
        var actor = Token();
        var ph = TimeSpan.FromHours(8);
        await AddAsync(
            Entry(new DateTimeOffset(2026, 3, 9, 23, 59, 0, ph), actor, summary: "prev day 23:59"),
            Entry(new DateTimeOffset(2026, 3, 10, 0, 30, 0, ph), actor, summary: "day 00:30"),
            Entry(new DateTimeOffset(2026, 3, 10, 23, 59, 0, ph), actor, summary: "day 23:59"),
            Entry(new DateTimeOffset(2026, 3, 11, 0, 0, 0, ph), actor, summary: "next day 00:00"));
        var pm = await PmClientAsync();

        var from = await ListAsync(pm, $"actorId={actor}&from=2026-03-10");
        var to = await ListAsync(pm, $"actorId={actor}&to=2026-03-10");
        var both = await ListAsync(pm, $"actorId={actor}&from=2026-03-10&to=2026-03-10");

        Assert.Equal(["next day 00:00", "day 23:59", "day 00:30"], from.Items.Select(i => i.Summary));
        Assert.Equal(["day 23:59", "day 00:30", "prev day 23:59"], to.Items.Select(i => i.Summary));
        Assert.Equal(["day 23:59", "day 00:30"], both.Items.Select(i => i.Summary));
        Assert.Equal(2, both.Total);
    }

    [Fact]
    public async Task The_extreme_dates_are_accepted()
    {
        var pm = await PmClientAsync();

        Assert.Equal(HttpStatusCode.OK, (await pm.GetAsync($"{Url}?from=0001-01-01&to=9999-12-31")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await pm.GetAsync($"{Url}?from=9999-12-31")).StatusCode);
    }

    [Fact]
    public async Task Search_matches_summary_target_label_and_actor_name_ignoring_case()
    {
        var actor = Token();
        var needle = "Zq" + Guid.NewGuid().ToString("N")[..8];
        var at = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        await AddAsync(
            Entry(at, actor, summary: $"Edited product {needle} here"),
            Entry(at.AddMinutes(1), actor, label: $"label {needle}", summary: "second"),
            Entry(at.AddMinutes(2), actor, actorName: $"Name {needle}", summary: "third"),
            Entry(at.AddMinutes(3), actor, summary: "unrelated"));
        var pm = await PmClientAsync();

        var page = await ListAsync(pm, $"actorId={actor}&search={needle.ToUpperInvariant()}");
        var none = await ListAsync(pm, $"actorId={actor}&search=nothing-like-this");

        Assert.Equal(["third", "second", $"Edited product {needle} here"], page.Items.Select(i => i.Summary));
        Assert.Equal(3, page.Total);
        Assert.Empty(none.Items);
    }

    [Fact]
    public async Task Search_does_not_treat_percent_and_underscore_as_wildcards()
    {
        var actor = Token();
        var at = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        await AddAsync(Entry(at, actor, summary: "plain"), Entry(at, actor, summary: "also plain"));
        var pm = await PmClientAsync();

        Assert.Empty((await ListAsync(pm, $"actorId={actor}&search=%25")).Items);
        Assert.Empty((await ListAsync(pm, $"actorId={actor}&search=p_ain")).Items);
    }

    [Fact]
    public async Task Search_finds_a_literal_underscore_or_percent_and_only_that()
    {
        var actor = Token();
        var at = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        await AddAsync(
            Entry(at, actor, summary: "renamed a_b today"),
            Entry(at.AddMinutes(1), actor, summary: "renamed aXb today"),
            Entry(at.AddMinutes(2), actor, summary: "discount 50% applied"),
            Entry(at.AddMinutes(3), actor, summary: "back\\slash kept"),
            Entry(at.AddMinutes(4), actor, summary: "plain"));
        var pm = await PmClientAsync();

        var underscore = await ListAsync(pm, $"actorId={actor}&search=a_b");
        var percent = await ListAsync(pm, $"actorId={actor}&search=50%25");
        var lone = await ListAsync(pm, $"actorId={actor}&search=%25");
        var backslash = await ListAsync(pm, $"actorId={actor}&search={Uri.EscapeDataString("back\\slash")}");

        Assert.Equal(["renamed a_b today"], underscore.Items.Select(i => i.Summary));
        Assert.Equal(["discount 50% applied"], percent.Items.Select(i => i.Summary));
        Assert.Equal(["discount 50% applied"], lone.Items.Select(i => i.Summary));
        Assert.Equal(["back\\slash kept"], backslash.Items.Select(i => i.Summary));
    }

    [Fact]
    public async Task All_the_filters_combine()
    {
        var actor = Token();
        var ph = TimeSpan.FromHours(8);
        await AddAsync(
            Entry(new DateTimeOffset(2026, 3, 10, 9, 0, 0, ph), actor, area: AuditAreas.Calendar, summary: "hit apple"),
            Entry(new DateTimeOffset(2026, 3, 10, 9, 0, 0, ph), actor, area: AuditAreas.Teams, summary: "wrong area apple"),
            Entry(new DateTimeOffset(2026, 3, 12, 9, 0, 0, ph), actor, area: AuditAreas.Calendar, summary: "wrong day apple"),
            Entry(new DateTimeOffset(2026, 3, 10, 9, 0, 0, ph), actor, area: AuditAreas.Calendar, summary: "wrong text pear"),
            Entry(new DateTimeOffset(2026, 3, 10, 9, 0, 0, ph), actor + "z", area: AuditAreas.Calendar, summary: "wrong actor apple"));

        var page = await ListAsync(await PmClientAsync(), $"actorId={actor}&area=Calendar&from=2026-03-10&to=2026-03-11&search=apple");

        Assert.Equal(["hit apple"], page.Items.Select(i => i.Summary));
        Assert.Equal(1, page.Total);
    }

    [Theory]
    [InlineData("from=2026-3-10")]
    [InlineData("from=10/03/2026")]
    [InlineData("from=2026-02-30")]
    [InlineData("from=nope")]
    public async Task A_bad_from_date_is_a_400(string query)
    {
        var response = await (await PmClientAsync()).GetAsync($"{Url}?{query}");

        Assert.Equal(["Date is invalid."], await ErrorsAsync(response, "from"));
    }

    [Theory]
    [InlineData("to=2026-03-10T00:00:00")]
    [InlineData("to=20260310")]
    [InlineData("to=2026-13-01")]
    public async Task A_bad_to_date_is_a_400(string query)
    {
        var response = await (await PmClientAsync()).GetAsync($"{Url}?{query}");

        Assert.Equal(["Date is invalid."], await ErrorsAsync(response, "to"));
    }

    [Fact]
    public async Task A_bad_area_is_a_400()
    {
        var response = await (await PmClientAsync()).GetAsync($"{Url}?area=Nope");

        Assert.Equal(["Area is invalid."], await ErrorsAsync(response, "area"));
    }

    [Fact]
    public async Task Every_bad_filter_is_reported_together()
    {
        var response = await (await PmClientAsync()).GetAsync($"{Url}?from=x&to=y&area=z");

        Assert.Equal(["Date is invalid."], await ErrorsAsync(response, "from"));
        Assert.Equal(["Date is invalid."], await ErrorsAsync(response, "to"));
        Assert.Equal(["Area is invalid."], await ErrorsAsync(response, "area"));
    }


    // ---- role ----

    [Fact]
    public async Task A_role_narrows_the_log_to_entries_by_accounts_that_hold_it_now()
    {
        var token = Token();
        var leadId = await UserIdAsync(Roles.Lead);
        var memberId = await UserIdAsync(Roles.Member);
        var at = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        await AddAsync(
            Entry(at, leadId, summary: $"{token} by lead"),
            Entry(at.AddMinutes(1), memberId, summary: $"{token} by other"),
            Entry(at.AddMinutes(2), Token(), summary: $"{token} by someone with no account"),
            new AuditEntry
            {
                At = at.AddMinutes(3), Area = AuditAreas.SignIn, Action = "auth.login_failed", Summary = $"{token} failed sign-in", Username = "x",
            });
        var pm = await PmClientAsync();

        var lead = await ListAsync(pm, $"role=Lead&search={token}");
        var lower = await ListAsync(pm, $"role=member&search={token}");
        var everyone = await ListAsync(pm, $"search={token}");
        var mismatch = await ListAsync(pm, $"role=Lead&actorId={memberId}&search={token}");
        var match = await ListAsync(pm, $"role=Lead&actorId={leadId}&search={token}");
        var blank = await ListAsync(pm, $"role=&search={token}");

        Assert.Equal([$"{token} by lead"], lead.Items.Select(i => i.Summary));
        Assert.Equal([$"{token} by other"], lower.Items.Select(i => i.Summary));
        Assert.Equal(4, everyone.Total);
        Assert.Empty(mismatch.Items);
        Assert.Equal([$"{token} by lead"], match.Items.Select(i => i.Summary));
        Assert.Equal(4, blank.Total);
        Assert.Equal(1, lead.Total);
    }

    [Fact]
    public async Task A_bad_role_is_a_400()
    {
        var response = await (await PmClientAsync()).GetAsync($"{Url}?role=NoSuchRole");

        Assert.Equal(["Role is invalid."], await ErrorsAsync(response, "role"));
    }

    [Fact]
    public async Task A_custom_role_can_be_filtered_on()
    {
        var token = Token();
        var role = await factory.CreateCustomRoleAsync();
        var username = await factory.CreateUserAsync(Roles.Lead);
        var id = await factory.WithDbAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.UserName == username);
            var roleId = await db.Roles.Where(r => r.Name == role).Select(r => r.Id).SingleAsync();
            db.UserRoles.RemoveRange(db.UserRoles.Where(r => r.UserId == user.Id));
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = roleId });
            await db.SaveChangesAsync();
            return user.Id;
        });
        await AddAsync(Entry(DateTimeOffset.UtcNow, id, summary: $"{token} custom"));

        var page = await ListAsync(await PmClientAsync(), $"role={role}&search={token}");

        Assert.Equal([$"{token} custom"], page.Items.Select(i => i.Summary));
    }

    // ---- /filters ----

    [Fact]
    public async Task Filters_lists_each_actor_once_with_the_latest_name_ordered_by_name_and_every_area()
    {
        var idB = Token();
        var idA = Token();
        var prefix = "Qa" + Guid.NewGuid().ToString("N")[..6];
        var at = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        await AddAsync(
            Entry(at, idB, actorName: $"{prefix} Old Name"),
            Entry(at.AddHours(2), idB, actorName: $"{prefix} Bella"),
            Entry(at.AddHours(1), idB, actorName: $"{prefix} Middle Name"),
            Entry(at, idA, actorName: $"{prefix} Aaron"),
            Entry(at.AddHours(1), idA, actorName: $"{prefix} Aaron"));

        var response = await (await PmClientAsync()).GetAsync($"{Url}/filters");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var filters = await response.ReadAsAsync<Filters>();
        var mine = filters.Actors.Where(a => a.Id == idA || a.Id == idB).ToList();
        Assert.Equal([(idA, $"{prefix} Aaron"), (idB, $"{prefix} Bella")], mine.Select(a => (a.Id, a.Name)));
        Assert.All(mine, a => Assert.Empty(a.Roles)); // not real accounts, so no roles
        Assert.Equal(filters.Actors.Count, filters.Actors.Select(a => a.Id).Distinct().Count());
        Assert.Equal(["Calendar", "Teams", "Holidays", "Users", "Roles", "Settings", "SignIn"], filters.Areas);
    }

    [Fact]
    public async Task Filters_leaves_out_entries_without_an_actor()
    {
        await AddAsync(new AuditEntry
        {
            At = DateTimeOffset.UtcNow, Area = AuditAreas.SignIn, Action = "auth.login_failed", Summary = "Failed sign-in for \"x\"", Username = "x",
        });

        var filters = await (await (await PmClientAsync()).GetAsync($"{Url}/filters")).ReadAsAsync<Filters>();

        Assert.DoesNotContain(filters.Actors, a => string.IsNullOrEmpty(a.Id));
    }


    [Fact]
    public async Task Filters_gives_each_actor_the_roles_it_holds_and_lists_those_roles_once()
    {
        var leadId = await UserIdAsync(Roles.Lead);
        var memberId = await UserIdAsync(Roles.Member);
        var at = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
        await AddAsync(Entry(at, leadId, "Sia Lead"), Entry(at, leadId, "Sia Lead"), Entry(at, memberId, "Ivan Member"));

        var filters = await (await (await PmClientAsync()).GetAsync($"{Url}/filters")).ReadAsAsync<Filters>();

        Assert.Equal([Roles.Lead], filters.Actors.Single(a => a.Id == leadId).Roles);
        Assert.Equal([Roles.Member], filters.Actors.Single(a => a.Id == memberId).Roles);
        Assert.Contains(Roles.Lead, filters.Roles);
        Assert.Contains(Roles.Member, filters.Roles);
        Assert.Equal(filters.Roles.Count, filters.Roles.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(filters.Roles.Order(StringComparer.OrdinalIgnoreCase), filters.Roles);
    }

    // ---- permissions ----

    public static TheoryData<string> Urls => [Url, $"{Url}/filters"];

    [Theory]
    [MemberData(nameof(Urls))]
    public async Task Pm_and_superadmin_can_read_but_lead_member_and_anonymous_cannot(string url)
    {
        Assert.Equal(HttpStatusCode.OK, (await (await factory.ClientAsync(Roles.PM)).GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await factory.ClientAsync(Roles.SuperAdmin)).GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await factory.ClientAsync(Roles.Lead)).GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await factory.ClientAsync(Roles.Member)).GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(url)).StatusCode);
    }

    [Theory]
    [MemberData(nameof(Urls))]
    public async Task A_custom_role_granted_audit_through_the_role_matrix_can_read(string url)
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var role = await factory.CreateCustomRoleAsync();
        var before = await factory.ClientAsync(role);
        Assert.Equal(HttpStatusCode.Forbidden, (await before.GetAsync(url)).StatusCode);

        await RolesApi.SetAsync(superAdmin, role, Permissions.Audit);

        var client = await factory.ClientAsync(role);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task The_audit_log_has_no_write_route(string method)
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        foreach (var url in new[] { Url, $"{Url}/filters", $"{Url}/{Guid.NewGuid()}" })
        {
            var response = await superAdmin.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, $"{method} {url} gave {response.StatusCode}");
        }
    }
}
