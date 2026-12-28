using System.Net;
using TaskManagement.Api.Endpoints;
using TaskManagement.Application.Auth;
using TaskManagement.Application.Rbac;
using TaskManagement.Domain.Auth;
using TaskManagement.Infrastructure.Caching;
using TaskManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace TaskManagement.Api.Tests;

/// <summary>Shared helpers for the roles tests.</summary>
internal static class RolesApi
{
    public const string Url = "/api/admin/roles";

    public static readonly string[] AllKeys = ["calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "system_config", "roles", "audit"];

    public static async Task<RolesResponse> GetAsync(HttpClient superAdmin) =>
        await (await superAdmin.GetAsync(Url)).ReadAsAsync<RolesResponse>();

    public static Task<HttpResponseMessage> PutAsync(HttpClient client, params object[] roles) =>
        client.PutJsonAsync(Url, new { roles });

    public static object Item(string name, params string[] permissions) => new { name, permissions };

    public static string[] Of(RolesResponse response, string role) =>
        response.Roles.Single(r => r.Name == role).Permissions;

    /// <summary>Replaces one role's grants through the API (asserting success).</summary>
    public static async Task SetAsync(HttpClient superAdmin, string role, params string[] permissions) =>
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(superAdmin, Item(role, permissions))).StatusCode);
}

/// <summary>
/// The roles API. Each test that changes grants puts them back, because the class shares one host and database.
/// </summary>
public class RolesTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly string[] PmDefaults = ["calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "audit"];
    private static readonly string[] LeadDefaults = ["calendar_view", "calendar_manage"];
    private static readonly string[] MemberDefaults = ["calendar_view"];

    // ---- authorization ----

    [Fact]
    public async Task Anonymous_requests_are_unauthorized()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(RolesApi.Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RolesApi.PutAsync(client, RolesApi.Item("Lead"))).StatusCode);
    }

    [Theory]
    [InlineData(Roles.PM)]
    [InlineData(Roles.Lead)]
    [InlineData(Roles.Member)]
    public async Task Everyone_but_the_superadmin_is_forbidden_by_default(string role)
    {
        var client = await factory.ClientAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(RolesApi.Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await RolesApi.PutAsync(client, RolesApi.Item("Lead", "teams"))).StatusCode);
    }

    // ---- list ----

    [Fact]
    public async Task List_returns_the_registry_and_the_four_roles_in_order()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var response = await RolesApi.GetAsync(superAdmin);

        Assert.Equal(RolesApi.AllKeys, response.Permissions.Select(p => p.Key));
        Assert.Equal(
            ["Scheduler", "Manage Scheduler", "All teams", "Teams", "Holidays", "Users", "System Config", "Roles", "Audit log"],
            response.Permissions.Select(p => p.Label));
        Assert.All(response.Permissions, p => Assert.False(string.IsNullOrWhiteSpace(p.Description)));
        // The class shares one database, so custom roles made by other tests may follow the four built-in ones.
        Assert.Equal([Roles.SuperAdmin, Roles.PM, Roles.Lead, Roles.Member], response.Roles.Take(4).Select(r => r.Name));
        Assert.Equal([true, false, false, false], response.Roles.Take(4).Select(r => r.Locked));
        Assert.Equal([true, true, true, true], response.Roles.Take(4).Select(r => r.BuiltIn));
        Assert.Equal(RolesApi.AllKeys, RolesApi.Of(response, Roles.SuperAdmin));
        Assert.Equal(PmDefaults, RolesApi.Of(response, Roles.PM));
        Assert.Equal(LeadDefaults, RolesApi.Of(response, Roles.Lead));
        Assert.Equal(MemberDefaults, RolesApi.Of(response, Roles.Member));
    }

    [Fact]
    public async Task List_counts_the_users_in_each_role()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var before = await RolesApi.GetAsync(superAdmin);
        await factory.CreateUserAsync(Roles.Lead);
        await factory.CreateUserAsync(Roles.Lead);

        var after = await RolesApi.GetAsync(superAdmin);

        Assert.Equal(1, after.Roles.Single(r => r.Name == Roles.SuperAdmin).UserCount);
        Assert.Equal(1, after.Roles.Single(r => r.Name == Roles.PM).UserCount);
        Assert.Equal(before.Roles.Single(r => r.Name == Roles.Lead).UserCount + 2, after.Roles.Single(r => r.Name == Roles.Lead).UserCount);
    }

    // ---- save ----

    [Fact]
    public async Task Save_replaces_the_listed_roles_only_and_returns_the_new_matrix()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        try
        {
            var response = await RolesApi.PutAsync(superAdmin,
                RolesApi.Item("Lead", "calendar_view", "teams"),
                RolesApi.Item("Member", "calendar_view", "holidays"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var saved = await response.ReadAsAsync<RolesResponse>();
            Assert.Equal(["calendar_view", "teams"], RolesApi.Of(saved, Roles.Lead));
            Assert.Equal(["calendar_view", "holidays"], RolesApi.Of(saved, Roles.Member));
            Assert.Equal(PmDefaults, RolesApi.Of(saved, Roles.PM)); // not listed, not touched
            Assert.Equal(RolesApi.AllKeys, RolesApi.Of(saved, Roles.SuperAdmin));
            Assert.Equal(RolesApi.Of(saved, Roles.Lead), RolesApi.Of(await RolesApi.GetAsync(superAdmin), Roles.Lead));
        }
        finally
        {
            await RolesApi.SetAsync(superAdmin, Roles.Lead, "calendar_view", "calendar_manage");
            await RolesApi.SetAsync(superAdmin, Roles.Member, "calendar_view");
        }
    }

    [Fact]
    public async Task Duplicate_permission_keys_are_stored_once_and_the_order_follows_the_registry()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        try
        {
            var response = await RolesApi.PutAsync(superAdmin, RolesApi.Item("Lead", "holidays", "teams", "holidays", "TEAMS"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(["teams", "holidays"], RolesApi.Of(await response.ReadAsAsync<RolesResponse>(), Roles.Lead));
            Assert.Equal(2, await factory.WithDbAsync(db => db.RolePermissions.CountAsync(r => r.RoleName == Roles.Lead)));
        }
        finally
        {
            await RolesApi.SetAsync(superAdmin, Roles.Lead, "calendar_view", "calendar_manage");
        }
    }

    [Fact]
    public async Task A_role_can_be_emptied_and_then_has_no_access()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var person = await factory.ClientAsync(Roles.Lead);
        try
        {
            var response = await RolesApi.PutAsync(superAdmin, RolesApi.Item("Lead"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Empty(RolesApi.Of(await response.ReadAsAsync<RolesResponse>(), Roles.Lead));
            Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/admin/teams")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/admin/holidays")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/auth/me")).StatusCode); // still signed in, just no modules
        }
        finally
        {
            await RolesApi.SetAsync(superAdmin, Roles.Lead, "calendar_view", "calendar_manage");
        }
    }

    [Fact]
    public async Task Role_names_are_matched_case_insensitively()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var response = await RolesApi.PutAsync(superAdmin, RolesApi.Item(" lead ", "calendar_view", "calendar_manage"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---- custom roles ----

    [Fact]
    public async Task Custom_roles_are_listed_after_the_built_in_ones_by_name_and_their_modules_can_be_saved()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var zed = await factory.CreateCustomRoleAsync("Zed" + suffix);
        var abe = await factory.CreateCustomRoleAsync("abe" + suffix);

        var listed = await RolesApi.GetAsync(superAdmin);

        var names = listed.Roles.Select(r => r.Name).ToList();
        Assert.Equal([Roles.SuperAdmin, Roles.PM, Roles.Lead, Roles.Member], names.Take(4));
        Assert.True(names.IndexOf(abe) > 3 && names.IndexOf(abe) < names.IndexOf(zed)); // by name, ignoring case
        var custom = listed.Roles.Single(r => r.Name == zed);
        Assert.False(custom.BuiltIn);
        Assert.False(custom.Locked);
        Assert.Empty(custom.Permissions);
        Assert.Equal(0, custom.UserCount);

        var saved = await RolesApi.PutAsync(superAdmin, RolesApi.Item(zed, "teams", "audit"));

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(["teams", "audit"], RolesApi.Of(await saved.ReadAsAsync<RolesResponse>(), zed));
        Assert.Equal(["teams", "audit"], RolesApi.Of(await RolesApi.GetAsync(superAdmin), zed));
    }

    [Fact]
    public async Task A_custom_role_cannot_hold_the_superadmin_only_modules()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var custom = await factory.CreateCustomRoleAsync();

        var errors = await SettingsApi.ErrorsAsync(await RolesApi.PutAsync(superAdmin, RolesApi.Item(custom, "teams", "roles")));

        Assert.Equal([ReservedMessage], errors["roles[0].permissions"]);
    }

    [Fact]
    public async Task Saving_an_unknown_role_is_still_refused()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var errors = await SettingsApi.ErrorsAsync(await RolesApi.PutAsync(superAdmin, RolesApi.Item("NoSuchRole", "teams")));

        Assert.Equal(["Role not found."], errors["roles[0].name"]);
    }

    [Fact]
    public async Task A_custom_role_with_grants_gives_its_members_access_at_once()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var custom = await factory.CreateCustomRoleAsync();
        var member = await factory.ClientAsync(custom);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/admin/teams")).StatusCode);

        await RolesApi.SetAsync(superAdmin, custom, "teams");

        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync("/api/admin/teams")).StatusCode);
    }

    // ---- live effect ----

    [Fact]
    public async Task A_grant_change_takes_effect_immediately_without_signing_in_again()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var person = await factory.ClientAsync(Roles.Lead); // the token is issued once, before any change
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/admin/audit/filters")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/admin/teams")).StatusCode);
        try
        {
            await RolesApi.SetAsync(superAdmin, Roles.Lead, "teams", "holidays", "audit");
            Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/admin/teams")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/admin/audit/filters")).StatusCode);

            await RolesApi.SetAsync(superAdmin, Roles.Lead, "holidays", "audit");
            Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/admin/teams")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/admin/holidays")).StatusCode);
            var me = await (await person.GetAsync("/api/auth/me")).ReadAsAsync<MeResponse>();
            Assert.Equal(["holidays", "audit"], me.Permissions);
        }
        finally
        {
            await RolesApi.SetAsync(superAdmin, Roles.Lead, "calendar_view", "calendar_manage");
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/admin/teams")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/admin/audit/filters")).StatusCode);
    }

    [Fact]
    public async Task Managing_a_calendar_always_includes_seeing_it()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var custom = await factory.CreateCustomRoleAsync();

        await RolesApi.SetAsync(superAdmin, custom, "calendar_manage");

        Assert.Equal(["calendar_view", "calendar_manage"], RolesApi.Of(await RolesApi.GetAsync(superAdmin), custom));
    }

    // ---- System Config and Roles are reserved for SuperAdmin ----

    private const string ReservedMessage = "Only SuperAdmin can hold the 'roles' and 'system_config' modules.";

    [Theory]
    [InlineData(Roles.PM, "roles")]
    [InlineData(Roles.PM, "system_config")]
    [InlineData(Roles.Lead, "roles")]
    [InlineData(Roles.Member, "system_config")]
    public async Task Granting_a_superadmin_only_module_to_another_role_is_rejected_and_saves_nothing(string role, string permission)
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var before = await RolesApi.GetAsync(superAdmin);

        var errors = await SettingsApi.ErrorsAsync(await RolesApi.PutAsync(superAdmin,
            RolesApi.Item("Member", "calendar_view", "holidays"), // valid, but must not be saved either
            RolesApi.Item(role == Roles.Member ? Roles.Lead : role, "calendar_view", permission)));

        Assert.Equal(["roles[1].permissions"], errors.Keys);
        Assert.Equal([ReservedMessage], errors["roles[1].permissions"]);
        var after = await RolesApi.GetAsync(superAdmin);
        foreach (var name in Roles.BuiltIn)
            Assert.Equal(RolesApi.Of(before, name), RolesApi.Of(after, name));
    }

    [Fact]
    public async Task Both_reserved_modules_in_one_role_give_a_single_message()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var errors = await SettingsApi.ErrorsAsync(await RolesApi.PutAsync(superAdmin,
            RolesApi.Item("PM", "users", "system_config", "roles")));

        Assert.Equal([ReservedMessage], errors["roles[0].permissions"]);
    }

    [Fact]
    public async Task The_registry_marks_exactly_system_config_and_roles_as_superadmin_only()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var response = await RolesApi.GetAsync(superAdmin);

        Assert.Equal(
            ["system_config", "roles"],
            response.Permissions.Where(p => p.SuperAdminOnly).Select(p => p.Key));
        Assert.Equal(7, response.Permissions.Count(p => !p.SuperAdminOnly));
    }

    [Fact]
    public async Task A_stored_grant_of_a_superadmin_only_module_to_another_role_grants_nothing()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var pm = await factory.ClientAsync(Roles.PM);
        var person = await factory.ClientAsync(Roles.Lead);
        // Insert the rows behind the API's back, as a stale or hand-edited database could hold them.
        await factory.WithDbAsync(async db =>
        {
            db.RolePermissions.Add(new RolePermission { RoleName = Roles.PM, Permission = Permissions.SystemConfig });
            db.RolePermissions.Add(new RolePermission { RoleName = Roles.Lead, Permission = Permissions.Roles });
            await db.SaveChangesAsync();
            await factory.Services.GetRequiredService<PermissionCache>().RefreshAsync(db);
        });
        try
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await pm.GetAsync("/api/admin/settings")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync(RolesApi.Url)).StatusCode);
            Assert.DoesNotContain("system_config", (await (await pm.GetAsync("/api/auth/me")).ReadAsAsync<MeResponse>()).Permissions);
            var listed = await RolesApi.GetAsync(superAdmin);
            Assert.DoesNotContain("system_config", RolesApi.Of(listed, Roles.PM));
            Assert.DoesNotContain("roles", RolesApi.Of(listed, Roles.Lead));

            // The next save of those roles also clears the stray rows from the database.
            await RolesApi.SetAsync(superAdmin, Roles.PM, "calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "audit");
            await RolesApi.SetAsync(superAdmin, Roles.Lead, "calendar_view", "calendar_manage");
            Assert.Equal(0, await factory.WithDbAsync(db => db.RolePermissions.CountAsync(r => r.Permission == "system_config" || r.Permission == "roles")));
        }
        finally
        {
            await factory.WithDbAsync(async db =>
            {
                await db.RolePermissions.Where(r => r.Permission == "system_config" || r.Permission == "roles").ExecuteDeleteAsync();
                await factory.Services.GetRequiredService<PermissionCache>().RefreshAsync(db);
            });
        }
    }

    // ---- Users is reserved for PM and SuperAdmin ----

    private const string PmReservedMessage = "Only PM and SuperAdmin can hold the 'users' module.";

    [Theory]
    [InlineData(Roles.Lead)]
    [InlineData(Roles.Member)]
    [InlineData("custom")]
    public async Task Granting_the_users_module_to_a_role_other_than_pm_is_rejected_and_saves_nothing(string role)
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var name = role == "custom" ? await factory.CreateCustomRoleAsync(null, "teams") : role;
        var before = await RolesApi.GetAsync(superAdmin);

        var errors = await SettingsApi.ErrorsAsync(await RolesApi.PutAsync(superAdmin,
            RolesApi.Item(Roles.PM, "calendar_view", "calendar_manage", "all_teams", "teams", "audit"), // valid, but must not be saved either
            RolesApi.Item(name, "teams", "users")));

        Assert.Equal(["roles[1].permissions"], errors.Keys);
        Assert.Equal([PmReservedMessage], errors["roles[1].permissions"]);
        var after = await RolesApi.GetAsync(superAdmin);
        foreach (var each in new[] { Roles.PM, Roles.Lead, Roles.Member, name })
            Assert.Equal(RolesApi.Of(before, each), RolesApi.Of(after, each));
    }

    [Fact]
    public async Task The_registry_marks_users_as_pm_or_above_and_nothing_else()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var response = await RolesApi.GetAsync(superAdmin);

        Assert.Equal(["users"], response.Permissions.Where(p => p.PmOrAbove).Select(p => p.Key));
        Assert.Contains("users", RolesApi.Of(response, Roles.PM));
    }

    [Fact]
    public async Task A_stored_grant_of_the_users_module_to_a_role_other_than_pm_grants_nothing()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var person = await factory.ClientAsync(Roles.Lead);
        var custom = await factory.CreateCustomRoleAsync(null, "teams", "users"); // the stray grant is stored behind the API's back
        var member = await factory.ClientAsync(custom);
        await factory.WithDbAsync(async db =>
        {
            db.RolePermissions.Add(new RolePermission { RoleName = Roles.Lead, Permission = Permissions.Users });
            await db.SaveChangesAsync();
            await factory.Services.GetRequiredService<PermissionCache>().RefreshAsync(db);
        });
        try
        {
            foreach (var client in new[] { person, member })
            {
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/users")).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/users/roles")).StatusCode);
                Assert.DoesNotContain("users", (await (await client.GetAsync("/api/auth/me")).ReadAsAsync<MeResponse>()).Permissions);
            }
            var listed = await RolesApi.GetAsync(superAdmin);
            Assert.DoesNotContain("users", RolesApi.Of(listed, Roles.Lead));
            Assert.DoesNotContain("users", RolesApi.Of(listed, custom));
        }
        finally
        {
            await factory.WithDbAsync(async db =>
            {
                await db.RolePermissions.Where(r => r.RoleName == Roles.Lead && r.Permission == "users").ExecuteDeleteAsync();
                await factory.Services.GetRequiredService<PermissionCache>().RefreshAsync(db);
            });
        }
    }

    // ---- what counts as losing a race ----

    [Fact]
    public void Only_a_unique_violation_or_a_concurrency_conflict_is_a_lost_race()
    {
        static PostgresException Postgres(string sqlState) => new("boom", "ERROR", "ERROR", sqlState);

        Assert.True(RoleEndpoints.IsLostRace(new DbUpdateException("x", Postgres(PostgresErrorCodes.UniqueViolation))));
        Assert.True(RoleEndpoints.IsLostRace(new DbUpdateConcurrencyException("x")));
        Assert.False(RoleEndpoints.IsLostRace(new DbUpdateException("x", Postgres(PostgresErrorCodes.ForeignKeyViolation))));
        Assert.False(RoleEndpoints.IsLostRace(new DbUpdateException("x", Postgres(PostgresErrorCodes.SerializationFailure))));
        Assert.False(RoleEndpoints.IsLostRace(new DbUpdateException("x", new InvalidOperationException())));
        Assert.False(RoleEndpoints.IsLostRace(new DbUpdateException("x")));
        Assert.False(RoleEndpoints.IsLostRace(new InvalidOperationException("x")));
    }


    // ---- SuperAdmin is locked ----

    [Fact]
    public async Task The_superadmin_cannot_be_edited()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var response = await RolesApi.PutAsync(superAdmin,
            RolesApi.Item("Lead", "teams", "holidays"),
            RolesApi.Item("SuperAdmin"));

        var errors = await SettingsApi.ErrorsAsync(response);
        Assert.Equal(["roles[1].name"], errors.Keys);
        var after = await RolesApi.GetAsync(superAdmin);
        Assert.True(after.Roles.Single(r => r.Name == Roles.SuperAdmin).Locked);
        Assert.Equal(RolesApi.AllKeys, RolesApi.Of(after, Roles.SuperAdmin));
        Assert.Equal(0, await factory.WithDbAsync(db => db.RolePermissions.CountAsync(r => r.RoleName == Roles.SuperAdmin)));
    }

    // ---- validation ----

    [Fact]
    public async Task One_bad_item_saves_nothing()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var before = await RolesApi.GetAsync(superAdmin);

        var response = await RolesApi.PutAsync(superAdmin,
            RolesApi.Item("Lead", "calendar_view"),
            RolesApi.Item("Member", "teams", "not_a_module"));

        var errors = await SettingsApi.ErrorsAsync(response);
        Assert.Equal(["roles[1].permissions"], errors.Keys);
        Assert.Contains("not_a_module", errors["roles[1].permissions"].Single());
        var after = await RolesApi.GetAsync(superAdmin);
        Assert.Equal(RolesApi.Of(before, Roles.Lead), RolesApi.Of(after, Roles.Lead));
        Assert.Equal(RolesApi.Of(before, Roles.Member), RolesApi.Of(after, Roles.Member));
    }

    [Fact]
    public async Task Unknown_and_blank_roles_are_reported_on_that_item()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var errors = await SettingsApi.ErrorsAsync(await RolesApi.PutAsync(superAdmin,
            RolesApi.Item("Auditor", "teams"),
            RolesApi.Item("Lead", "teams"),
            RolesApi.Item("  ", "teams"),
            null!));

        Assert.Equal(["roles[0].name", "roles[2].name", "roles[3].name"], errors.Keys);
    }

    [Fact]
    public async Task A_role_listed_twice_is_an_error_on_the_repeat()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var errors = await SettingsApi.ErrorsAsync(await RolesApi.PutAsync(superAdmin,
            RolesApi.Item("Lead", "teams"),
            RolesApi.Item("Lead", "holidays"),
            RolesApi.Item("person")));

        Assert.Equal(["roles[1].name", "roles[2].name"], errors.Keys);
        Assert.Equal(LeadDefaults, RolesApi.Of(await RolesApi.GetAsync(superAdmin), Roles.Lead));
    }

    [Fact]
    public async Task Missing_or_empty_roles_is_an_error()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var empty = await SettingsApi.ErrorsAsync(await superAdmin.PutJsonAsync(RolesApi.Url, new { roles = Array.Empty<object>() }));
        var missing = await SettingsApi.ErrorsAsync(await superAdmin.PutJsonAsync(RolesApi.Url, new { }));
        var nothing = await SettingsApi.ErrorsAsync(await superAdmin.PutJsonAsync(RolesApi.Url, new { roles = (object?)null }));

        Assert.Equal(["roles"], empty.Keys);
        Assert.Equal(["roles"], missing.Keys);
        Assert.Equal(["roles"], nothing.Keys);
    }

    [Fact]
    public async Task Null_permissions_is_an_error_but_an_empty_list_is_allowed()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var errors = await SettingsApi.ErrorsAsync(await superAdmin.PutJsonAsync(RolesApi.Url,
            new { roles = new[] { new { name = "Lead", permissions = (string[]?)null } } }));

        Assert.Equal(["roles[0].permissions"], errors.Keys);
        Assert.Equal(LeadDefaults, RolesApi.Of(await RolesApi.GetAsync(superAdmin), Roles.Lead));
    }

    [Fact]
    public async Task Binding_failures_are_reported_as_validation_problems_not_server_errors()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var response = await superAdmin.PutJsonAsync(RolesApi.Url, new { roles = "Lead" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- cache refresh failure ----

    [Fact]
    public async Task A_failed_cache_refresh_after_a_committed_write_does_not_fail_the_request()
    {
        var cache = new FlakyPermissionCache();
        using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<PermissionCache>(cache)));
        var superAdmin = await SystemSettingsTests.SuperAdminOnAsync(host);
        try
        {
            cache.FailRefresh = true;

            var response = await RolesApi.PutAsync(superAdmin, RolesApi.Item("Member", "calendar_view", "holidays"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            cache.FailRefresh = false;
            Assert.Equal(["calendar_view", "holidays"], RolesApi.Of(await RolesApi.GetAsync(superAdmin), Roles.Member)); // really committed
        }
        finally
        {
            cache.FailRefresh = false;
            await RolesApi.SetAsync(superAdmin, Roles.Member, "calendar_view");
        }
    }
}

/// <summary>A cache whose refresh can be made to throw (always, or for the next few calls), to prove a committed write still succeeds.</summary>
internal sealed class FlakyPermissionCache : PermissionCache
{
    private int _failuresLeft;

    public bool FailRefresh { get; set; }

    /// <summary>The next <paramref name="count"/> refreshes throw, then it behaves again.</summary>
    public void FailNext(int count) => Interlocked.Exchange(ref _failuresLeft, count);

    public override Task RefreshAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        if (FailRefresh || Interlocked.Decrement(ref _failuresLeft) >= 0)
            throw new InvalidOperationException("refresh failed");
        Interlocked.Exchange(ref _failuresLeft, 0);
        return base.RefreshAsync(db, cancellationToken);
    }
}