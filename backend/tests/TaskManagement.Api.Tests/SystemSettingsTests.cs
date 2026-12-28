using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TaskManagement.Application.Auth;
using TaskManagement.Application.Settings;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Settings;
using TaskManagement.Infrastructure.Caching;
using TaskManagement.Infrastructure.Persistence;
using TaskManagement.Infrastructure.Seeding;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManagement.Api.Tests;

/// <summary>Shared helpers for the system-settings tests.</summary>
internal static class SettingsApi
{
    public const string Url = "/api/admin/settings";

    public static async Task<List<SystemSettingDto>> ListAsync(HttpClient superAdmin) =>
        await (await superAdmin.GetAsync(Url)).ReadAsAsync<List<SystemSettingDto>>();

    public static async Task<SystemSettingDto> GetAsync(HttpClient superAdmin, string name) =>
        (await ListAsync(superAdmin)).Single(s => s.Name == name);

    public static Task<HttpResponseMessage> PutAsync(HttpClient superAdmin, params object[] items) =>
        superAdmin.PutJsonAsync(Url, new { items });

    public static object Item(Guid id, string? value, string? remarks = null) => new { id, value, remarks };

    /// <summary>Changes one setting's value through the API and returns a handle that puts the previous value back.</summary>
    public static async Task<IAsyncDisposable> OverrideAsync(HttpClient superAdmin, string name, string value)
    {
        var current = await GetAsync(superAdmin, name);
        var response = await PutAsync(superAdmin, Item(current.Id, value, current.Remarks));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return new Restore(superAdmin, current);
    }

    private sealed class Restore(HttpClient superAdmin, SystemSettingDto original) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() =>
            (await PutAsync(superAdmin, Item(original.Id, original.Value, original.Remarks))).EnsureSuccessStatusCode();
    }

    /// <summary>The validation errors of a 400 response, keyed like the API (e.g. "items[1].value").</summary>
    public static async Task<Dictionary<string, string[]>> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(e => e.GetString()!).ToArray());
    }
}

public class SystemSettingsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string NewName() => "custom_setting_" + Guid.NewGuid().ToString("N")[..10];

    private static async Task<SystemSettingDto> CreateAsync(HttpClient superAdmin, string? name = null, string value = "v", string? remarks = null)
    {
        var response = await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = name ?? NewName(), value, remarks });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsAsync<SystemSettingDto>();
    }

    // ---- authorization ----

    [Fact]
    public async Task Anonymous_requests_are_unauthorized()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(SettingsApi.Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostJsonAsync(SettingsApi.Url, new { name = "A", value = "1" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PutJsonAsync(SettingsApi.Url, new { items = Array.Empty<object>() })).StatusCode);
    }

    [Theory]
    [InlineData(Roles.PM)]
    [InlineData(Roles.Lead)]
    [InlineData(Roles.Member)]
    public async Task Pm_lead_and_members_are_forbidden(string role)
    {
        var client = await factory.ClientAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(SettingsApi.Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostJsonAsync(SettingsApi.Url, new { name = "A", value = "1" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutJsonAsync(SettingsApi.Url, new { items = Array.Empty<object>() })).StatusCode);
    }

    [Fact]
    public async Task The_superadmin_can_list_create_and_update()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        Assert.Equal(HttpStatusCode.OK, (await superAdmin.GetAsync(SettingsApi.Url)).StatusCode);
        var created = await CreateAsync(superAdmin);
        Assert.Equal(HttpStatusCode.OK, (await SettingsApi.PutAsync(superAdmin, SettingsApi.Item(created.Id, "changed"))).StatusCode);
    }

    [Fact]
    public async Task There_is_no_delete_route()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var created = await CreateAsync(superAdmin);

        var collection = await superAdmin.DeleteAsync(SettingsApi.Url);
        var single = await superAdmin.DeleteAsync($"{SettingsApi.Url}/{created.Id}");

        Assert.Contains(collection.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.Contains(single.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.Contains(await SettingsApi.ListAsync(superAdmin), s => s.Id == created.Id);
    }

    // ---- list ----

    [Fact]
    public async Task The_list_contains_the_built_ins_with_their_defaults_ordered_by_name()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var list = await SettingsApi.ListAsync(superAdmin);

        foreach (var definition in SettingDefinitions.All)
        {
            var row = Assert.Single(list, s => s.Name == definition.Name);
            Assert.Equal(definition.Remarks, row.Remarks);
            Assert.True(row.ModifiedOn > DateTimeOffset.UtcNow.AddHours(-1));
            Assert.Equal(definition.DefaultValue, row.Value);
        }
        Assert.Equal(8, SettingDefinitions.All.Count);
        Assert.Equal(
            list.Select(s => s.Name.ToUpperInvariant()).OrderBy(n => n, StringComparer.Ordinal),
            list.Select(s => s.Name.ToUpperInvariant()));
    }

    // ---- create ----

    [Fact]
    public async Task Creating_a_setting_returns_201_and_the_new_row()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var name = NewName();

        var response = await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = $"  {name}  ", value = "  hello  ", remarks = "  why  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadAsAsync<SystemSettingDto>();
        Assert.Equal(name, created.Name);
        Assert.Equal("hello", created.Value);
        Assert.Equal("why", created.Remarks);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.True(created.ModifiedOn > DateTimeOffset.UtcNow.AddMinutes(-5));
        Assert.Contains(await SettingsApi.ListAsync(superAdmin), s => s.Id == created.Id && s.Value == "hello");
    }

    [Fact]
    public async Task Blank_remarks_are_stored_as_null()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var created = await CreateAsync(superAdmin, remarks: "   ");

        Assert.Null(created.Remarks);
    }

    [Fact]
    public async Task A_name_that_differs_only_by_case_is_a_duplicate()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var created = await CreateAsync(superAdmin);

        var response = await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = created.Name.ToUpperInvariant(), value = "x" });

        var errors = await SettingsApi.ErrorsAsync(response);
        Assert.Contains("already exists", errors["name"][0]);
    }

    [Fact]
    public async Task A_built_in_name_is_a_duplicate_in_any_case()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var response = await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = "SCHEDULER_MEMBERS_PER_DAY", value = "5" });

        var errors = await SettingsApi.ErrorsAsync(response);
        Assert.Contains("already exists", errors["name"][0]);
    }

    [Fact]
    public async Task A_name_is_lower_cased_on_create()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var response = await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = $"  Shop_Foo_{suffix.ToUpperInvariant()}  ", value = "x" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadAsAsync<SystemSettingDto>();
        Assert.Equal($"shop_foo_{suffix}", created.Name);
        Assert.Contains(await SettingsApi.ListAsync(superAdmin), s => s.Id == created.Id && s.Name == $"shop_foo_{suffix}");
    }

    [Fact]
    public async Task A_rejected_name_gets_the_snake_case_hint()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var errors = await SettingsApi.ErrorsAsync(await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = "Shop.PageSize2", value = "x" }));

        Assert.Equal("Use lowercase letters, digits and underscores, starting with a letter (e.g. audit_page_size).", errors["name"][0]);
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("-leading-dash")]
    [InlineData(".leading.dot")]
    [InlineData("_leading_underscore")]
    [InlineData("shop.page_size")]
    [InlineData("shop-page-size")]
    [InlineData("Shop.PageSize")]
    [InlineData("9lives")]
    [InlineData("1_leading_digit")]
    [InlineData("semi;colon")]
    [InlineData("slash/name")]
    [InlineData("josé")]
    [InlineData("trailing\nnewline\n")]
    public async Task A_name_that_does_not_match_the_pattern_is_rejected(string name)
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var response = await superAdmin.PostJsonAsync(SettingsApi.Url, new { name, value = "x" });

        var errors = await SettingsApi.ErrorsAsync(response);
        Assert.Contains("name", errors.Keys);
    }

    [Theory]
    [InlineData("scheduler_members_per_day2")]
    [InlineData("a")]
    [InlineData("a9")]
    [InlineData("under_score_9")]
    [InlineData("MixedCase_Name")]
    public async Task Valid_names_are_accepted(string name)
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var unique = $"{name}_{Guid.NewGuid():N}"[..(name.Length + 9)];

        var response = await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = unique, value = "x" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Name_value_and_remarks_have_length_limits_and_the_value_is_required()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var longName = await SettingsApi.ErrorsAsync(await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = new string('a', 101), value = "x" }));
        var longValue = await SettingsApi.ErrorsAsync(await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = NewName(), value = new string('v', 501) }));
        var longRemarks = await SettingsApi.ErrorsAsync(await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = NewName(), value = "x", remarks = new string('r', 501) }));
        var emptyValue = await SettingsApi.ErrorsAsync(await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = NewName(), value = "   " }));
        var missingName = await SettingsApi.ErrorsAsync(await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = "", value = "x" }));

        Assert.Contains("name", longName.Keys);
        Assert.Contains("value", longValue.Keys);
        Assert.Contains("remarks", longRemarks.Keys);
        Assert.Contains("value", emptyValue.Keys);
        Assert.Contains("name", missingName.Keys);
        // Exactly at the limits is fine.
        var atLimits = await superAdmin.PostJsonAsync(SettingsApi.Url,
            new { name = new string('b', 100), value = new string('v', 500), remarks = new string('r', 500) });
        Assert.Equal(HttpStatusCode.Created, atLimits.StatusCode);
    }

    [Fact]
    public async Task All_field_errors_are_reported_together()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var errors = await SettingsApi.ErrorsAsync(await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = "bad name", value = "", remarks = new string('r', 501) }));

        Assert.Equal(new[] { "name", "remarks", "value" }, errors.Keys.OrderBy(k => k));
    }

    // ---- bulk update ----

    [Fact]
    public async Task A_bulk_update_changes_value_and_remarks_and_returns_the_full_list()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var a = await CreateAsync(superAdmin, value: "a1", remarks: "ra");
        var b = await CreateAsync(superAdmin, value: "b1");

        var response = await SettingsApi.PutAsync(superAdmin,
            SettingsApi.Item(a.Id, "  a2  ", "  new remark  "),
            SettingsApi.Item(b.Id, "b1", "added"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.ReadAsAsync<List<SystemSettingDto>>();
        Assert.True(list.Count >= 7); // the built-ins plus the custom rows
        var updatedA = list.Single(s => s.Id == a.Id);
        Assert.Equal("a2", updatedA.Value);
        Assert.Equal("new remark", updatedA.Remarks);
        Assert.Equal(a.Name, updatedA.Name);
        Assert.Equal("added", list.Single(s => s.Id == b.Id).Remarks);
    }

    [Fact]
    public async Task Clearing_the_remarks_stores_null()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var a = await CreateAsync(superAdmin, remarks: "something");

        var list = await (await SettingsApi.PutAsync(superAdmin, SettingsApi.Item(a.Id, a.Value, ""))).ReadAsAsync<List<SystemSettingDto>>();

        Assert.Null(list.Single(s => s.Id == a.Id).Remarks);
    }

    [Fact]
    public async Task ModifiedOn_moves_only_for_rows_whose_value_or_remarks_changed()
    {
        var clock = new MutableClock(new DateTimeOffset(DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, TimeSpan.Zero));
        using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<TimeProvider>(clock)));
        var superAdmin = await SuperAdminOnAsync(host);
        var valueChanged = await CreateAsync(superAdmin, value: "1", remarks: "r");
        var remarksChanged = await CreateAsync(superAdmin, value: "1", remarks: "r");
        var untouched = await CreateAsync(superAdmin, value: "1", remarks: "r");
        var sameAfterTrim = await CreateAsync(superAdmin, value: "1", remarks: "r");
        clock.Advance(TimeSpan.FromHours(1));

        var response = await SettingsApi.PutAsync(superAdmin,
            SettingsApi.Item(valueChanged.Id, "2", "r"),
            SettingsApi.Item(remarksChanged.Id, "1", "r2"),
            SettingsApi.Item(untouched.Id, "1", "r"),
            SettingsApi.Item(sameAfterTrim.Id, "  1 ", "  r  "));

        var list = await response.ReadAsAsync<List<SystemSettingDto>>();
        Assert.Equal(clock.GetUtcNow(), list.Single(s => s.Id == valueChanged.Id).ModifiedOn);
        Assert.Equal(clock.GetUtcNow(), list.Single(s => s.Id == remarksChanged.Id).ModifiedOn);
        Assert.Equal(untouched.ModifiedOn, list.Single(s => s.Id == untouched.Id).ModifiedOn);
        Assert.Equal(sameAfterTrim.ModifiedOn, list.Single(s => s.Id == sameAfterTrim.Id).ModifiedOn);
        Assert.True(untouched.ModifiedOn < clock.GetUtcNow());
        // A built-in that was not part of the request keeps its seeded timestamp.
        Assert.All(list.Where(s => SettingDefinitions.All.Any(d => d.Name == s.Name)), s => Assert.True(s.ModifiedOn < clock.GetUtcNow()));
    }

    [Fact]
    public async Task One_invalid_row_saves_nothing()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var good = await CreateAsync(superAdmin, value: "keep", remarks: "keep");
        var bad = await CreateAsync(superAdmin, value: "keep2");
        var before = await SettingsApi.GetAsync(superAdmin, good.Name);

        var response = await SettingsApi.PutAsync(superAdmin,
            SettingsApi.Item(good.Id, "changed", "changed"),
            SettingsApi.Item(bad.Id, "   "));

        var errors = await SettingsApi.ErrorsAsync(response);
        Assert.Equal(new[] { "items[1].value" }, errors.Keys);
        var list = await SettingsApi.ListAsync(superAdmin);
        var after = list.Single(s => s.Id == good.Id);
        Assert.Equal("keep", after.Value);
        Assert.Equal("keep", after.Remarks);
        Assert.Equal(before.ModifiedOn, after.ModifiedOn);
    }

    [Fact]
    public async Task Errors_are_keyed_by_the_index_in_the_request_array()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var a = await CreateAsync(superAdmin);
        var b = await CreateAsync(superAdmin);
        var c = await CreateAsync(superAdmin);

        var errors = await SettingsApi.ErrorsAsync(await SettingsApi.PutAsync(superAdmin,
            SettingsApi.Item(a.Id, "fine"),
            SettingsApi.Item(b.Id, "", "ok"),
            SettingsApi.Item(c.Id, "fine", new string('r', 501)),
            SettingsApi.Item(Guid.NewGuid(), "x")));

        Assert.Equal(new[] { "items[1].value", "items[2].remarks", "items[3].id" }, errors.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal("Setting not found.", errors["items[3].id"][0]);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("51")]
    [InlineData("-3")]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("1e2")]
    [InlineData("1,5")]
    public async Task A_built_in_whole_number_setting_rejects_out_of_range_and_non_integer_values(string value)
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var setting = await SettingsApi.GetAsync(superAdmin, SettingNames.MembersPerDay);

        var errors = await SettingsApi.ErrorsAsync(await SettingsApi.PutAsync(superAdmin, SettingsApi.Item(setting.Id, value)));

        Assert.Equal("Enter a whole number from 1 to 50.", errors["items[0].value"][0]);
        Assert.Equal(setting.Value, (await SettingsApi.GetAsync(superAdmin, setting.Name)).Value);
    }

    [Fact]
    public async Task A_built_in_message_states_its_own_range()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var months = await SettingsApi.GetAsync(superAdmin, SettingNames.FairnessMonths);

        var errors = await SettingsApi.ErrorsAsync(await SettingsApi.PutAsync(superAdmin, SettingsApi.Item(months.Id, "13")));

        Assert.Equal("Enter a whole number from 0 to 12.", errors["items[0].value"][0]);
    }

    [Fact]
    public async Task Built_in_values_are_stored_in_canonical_form()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        await using var whole = await SettingsApi.OverrideAsync(superAdmin, SettingNames.MembersPerDay, "007");

        Assert.Equal("7", (await SettingsApi.GetAsync(superAdmin, SettingNames.MembersPerDay)).Value);
    }

    [Fact]
    public async Task Custom_settings_accept_any_text()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var setting = await CreateAsync(superAdmin, value: "1");

        var response = await SettingsApi.PutAsync(superAdmin, SettingsApi.Item(setting.Id, "not a number, 0, -5, or anything"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_or_missing_id_is_reported_on_that_item()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var known = await CreateAsync(superAdmin);

        var unknown = await SettingsApi.ErrorsAsync(await SettingsApi.PutAsync(superAdmin, SettingsApi.Item(Guid.NewGuid(), "x")));
        var missing = await SettingsApi.ErrorsAsync(await SettingsApi.PutAsync(superAdmin, new { value = "x" }));
        var empty = await SettingsApi.ErrorsAsync(await SettingsApi.PutAsync(superAdmin, SettingsApi.Item(Guid.Empty, "x")));
        var nullItem = await SettingsApi.ErrorsAsync(await superAdmin.PutAsync(SettingsApi.Url,
            JsonContent.Create(new { items = new object?[] { new { id = known.Id, value = "y" }, null } })));

        Assert.Equal("Setting not found.", unknown["items[0].id"][0]);
        Assert.Contains("items[0].id", missing.Keys);
        Assert.Contains("items[0].id", empty.Keys);
        Assert.Contains("items[1].id", nullItem.Keys);
        // The valid first row of the last request was not saved either.
        Assert.Equal(known.Value, (await SettingsApi.GetAsync(superAdmin, known.Name)).Value);
    }

    [Fact]
    public async Task A_malformed_id_is_reported_on_that_item_not_as_a_whole_request_failure()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var known = await CreateAsync(superAdmin, value: "keep");

        var response = await superAdmin.PutAsync(SettingsApi.Url, new StringContent(
            $$"""{"items":[{"id":"{{known.Id}}","value":"changed"},{"id":"not-a-guid","value":"x"}]}""",
            System.Text.Encoding.UTF8, "application/json"));

        var errors = await SettingsApi.ErrorsAsync(response);
        Assert.Equal(new[] { "items[1].id" }, errors.Keys);
        Assert.Equal("keep", (await SettingsApi.GetAsync(superAdmin, known.Name)).Value);
    }

    [Fact]
    public async Task A_failed_cache_refresh_after_a_committed_write_does_not_fail_the_request()
    {
        var cache = new FlakyCache();
        using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<SystemSettingsCache>(cache)));
        var superAdmin = await SuperAdminOnAsync(host);
        var existing = await CreateAsync(superAdmin, value: "before");
        cache.FailRefresh = true;

        var created = await superAdmin.PostJsonAsync(SettingsApi.Url, new { name = NewName(), value = "v" });
        var updated = await SettingsApi.PutAsync(superAdmin, SettingsApi.Item(existing.Id, "after"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        cache.FailRefresh = false;
        Assert.Equal("after", (await SettingsApi.GetAsync(superAdmin, existing.Name)).Value); // the writes really were committed
    }

    [Fact]
    public async Task Duplicate_ids_are_rejected_on_the_repeat()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var a = await CreateAsync(superAdmin, value: "keep");

        var errors = await SettingsApi.ErrorsAsync(await SettingsApi.PutAsync(superAdmin,
            SettingsApi.Item(a.Id, "one"),
            SettingsApi.Item(a.Id, "two")));

        Assert.Equal(new[] { "items[1].id" }, errors.Keys);
        Assert.Equal("keep", (await SettingsApi.GetAsync(superAdmin, a.Name)).Value);
    }

    [Fact]
    public async Task Empty_or_missing_items_is_an_items_error()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var empty = await SettingsApi.ErrorsAsync(await superAdmin.PutJsonAsync(SettingsApi.Url, new { items = Array.Empty<object>() }));
        var missing = await SettingsApi.ErrorsAsync(await superAdmin.PutJsonAsync(SettingsApi.Url, new { }));
        var nullItems = await SettingsApi.ErrorsAsync(await superAdmin.PutAsync(SettingsApi.Url, JsonContent.Create(new { items = (object?)null })));

        Assert.Contains("items", empty.Keys);
        Assert.Contains("items", missing.Keys);
        Assert.Contains("items", nullItems.Keys);
    }

    [Fact]
    public async Task The_name_cannot_be_changed_through_a_bulk_update()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var a = await CreateAsync(superAdmin);

        var list = await (await superAdmin.PutJsonAsync(SettingsApi.Url, new { items = new[] { new { id = a.Id, name = "Renamed", value = "v2" } } }))
            .ReadAsAsync<List<SystemSettingDto>>();

        var row = list.Single(s => s.Id == a.Id);
        Assert.Equal(a.Name, row.Name);
        Assert.Equal("v2", row.Value);
    }

    // ---- seeding ----

    [Fact]
    public async Task Seeding_again_does_not_overwrite_an_edited_value_but_restores_a_missing_built_in()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var setting = await SettingsApi.GetAsync(superAdmin, SettingNames.AuditPageSize);
        await using var edited = await SettingsApi.OverrideAsync(superAdmin, SettingNames.AuditPageSize, "50");
        await SeedAsync();
        await SeedAsync();

        var after = await SettingsApi.ListAsync(superAdmin);
        Assert.Equal("50", after.Single(s => s.Name == SettingNames.AuditPageSize).Value);
        Assert.Equal(setting.Id, after.Single(s => s.Name == SettingNames.AuditPageSize).Id);
        Assert.Equal(SettingDefinitions.All.Count, after.Count(s => SettingDefinitions.All.Any(d => d.Name == s.Name)));

        // A built-in that is missing is inserted again, with its default value; the others are untouched.
        await factory.WithDbAsync(async db =>
            await db.SystemSettings.Where(s => s.NormalizedName == "SCHEDULER_MEMBERS_PER_DAY").ExecuteDeleteAsync());
        await SeedAsync();
        var reseeded = await SettingsApi.GetAsync(superAdmin, SettingNames.MembersPerDay);
        Assert.Equal("2", reseeded.Value);
        Assert.Equal("50", (await SettingsApi.GetAsync(superAdmin, SettingNames.AuditPageSize)).Value);
    }

    private async Task SeedAsync()
    {
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();
        await SystemSettingsSeeder.SeedAsync(scope.ServiceProvider);
    }

    internal static async Task<HttpClient> SuperAdminOnAsync(WebApplicationFactory<Program> host)
    {
        var client = host.CreateClient();
        var response = await client.PostJsonAsync("/api/auth/login", new { username = ApiFactory.SuperAdminUsername, password = ApiFactory.Password });
        response.EnsureSuccessStatusCode();
        var login = await response.ReadAsAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }
}

/// <summary>A cache whose refresh can be made to throw, to prove a committed write still succeeds.</summary>
internal sealed class FlakyCache : SystemSettingsCache
{
    public bool FailRefresh { get; set; }

    public override Task RefreshAsync(AppDbContext db, CancellationToken cancellationToken = default) =>
        FailRefresh ? throw new InvalidOperationException("refresh failed") : base.RefreshAsync(db, cancellationToken);
}

/// <summary>A clock that only moves when a test says so. It starts at the real time so issued JWTs stay valid.</summary>
internal sealed class MutableClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    public void Advance(TimeSpan by) => _now += by;
    public override DateTimeOffset GetUtcNow() => _now;
}

public class SystemSettingsCacheTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task An_invalid_stored_value_falls_back_to_the_built_in_default_without_throwing()
    {
        _ = factory.Server;
        var cache = factory.Services.GetRequiredService<SystemSettingsCache>();
        async Task SetRawAsync(string name, string value)
        {
            await factory.WithDbAsync(async db =>
            {
                await db.SystemSettings.Where(s => s.NormalizedName == name.ToUpperInvariant())
                    .ExecuteUpdateAsync(u => u.SetProperty(s => s.Value, value));
                await cache.RefreshAsync(db);
            });
        }

        await SetRawAsync(SettingNames.AuditPageSize, "abc");
        Assert.Equal(25, cache.GetInt(SettingNames.AuditPageSize));
        await SetRawAsync(SettingNames.AuditPageSize, "0");
        Assert.Equal(25, cache.GetInt(SettingNames.AuditPageSize));
        await SetRawAsync(SettingNames.AuditPageSize, "101");
        Assert.Equal(25, cache.GetInt(SettingNames.AuditPageSize));
        await SetRawAsync(SettingNames.AuditPageSize, "30");
        Assert.Equal(30, cache.GetInt(SettingNames.AuditPageSize));
    }

    [Fact]
    public void A_missing_row_gives_the_default_and_an_unknown_name_is_a_programming_error()
    {
        var cache = new SystemSettingsCache(); // never loaded: nothing is stored yet

        Assert.Equal(2, cache.GetInt(SettingNames.MembersPerDay));
        Assert.Throws<ArgumentException>(() => cache.GetInt("Not.ABuiltIn"));
        Assert.Throws<ArgumentException>(() => cache.GetDecimal(SettingNames.AuditPageSize)); // wrong type
    }

    [Fact]
    public async Task The_cache_is_refreshed_after_every_write()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var cache = factory.Services.GetRequiredService<SystemSettingsCache>();
        var before = cache.GetInt(SettingNames.AuditPageSize);

        await using (await SettingsApi.OverrideAsync(superAdmin, SettingNames.AuditPageSize, "77"))
            Assert.Equal(77, cache.GetInt(SettingNames.AuditPageSize));

        Assert.Equal(before, cache.GetInt(SettingNames.AuditPageSize));
    }
}
