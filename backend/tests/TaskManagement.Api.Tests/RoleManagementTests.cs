using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TaskManagement.Application.Rbac;
using TaskManagement.Domain.Auth;
using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Api.Tests;

/// <summary>Creating and deleting custom roles through the API.</summary>
public class RoleManagementTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string NewName() => "Role" + Guid.NewGuid().ToString("N")[..8];

    private static Task<HttpResponseMessage> CreateAsync(HttpClient client, string name) =>
        client.PostJsonAsync(RolesApi.Url, new { name });

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient client, string name) =>
        client.DeleteAsync($"{RolesApi.Url}/{Uri.EscapeDataString(name)}");

    private static async Task<string> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString()!;

    // ---- authorization ----

    [Fact]
    public async Task Anonymous_requests_are_unauthorized()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await CreateAsync(client, "Cashier")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await DeleteAsync(client, "Cashier")).StatusCode);
    }

    [Theory]
    [InlineData(Roles.PM)]
    [InlineData(Roles.Lead)]
    [InlineData(Roles.Member)]
    public async Task Everyone_but_the_superadmin_is_forbidden(string role)
    {
        var client = await factory.ClientAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await CreateAsync(client, NewName())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DeleteAsync(client, NewName())).StatusCode);
    }

    // ---- create ----

    [Fact]
    public async Task Create_adds_a_role_with_no_modules_and_lists_it()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var name = NewName();

        var response = await CreateAsync(superAdmin, $"  {name} ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var role = (await response.ReadAsAsync<RolesResponse>()).Roles.Single(r => r.Name == name);
        Assert.False(role.BuiltIn);
        Assert.False(role.Locked);
        Assert.Empty(role.Permissions);
        Assert.Equal(0, role.UserCount);
        Assert.Contains(name, (await RolesApi.GetAsync(superAdmin)).Roles.Select(r => r.Name));
    }

    [Theory]
    [InlineData("", "Role name is required.")]
    [InlineData("   ", "Role name is required.")]
    [InlineData("A", "Role name must be 2 to 40 characters.")]
    [InlineData("Abcdefghijklmnopqrstuvwxyzabcdefghijklmno", "Role name must be 2 to 40 characters.")]
    [InlineData("Cash_ier", "Role name can contain only letters, digits, spaces and hyphens.")]
    [InlineData("pm", "A role with this name already exists.")]
    [InlineData("SUPERADMIN", "A role with this name already exists.")]
    public async Task Create_validates_the_name(string name, string message)
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var response = await CreateAsync(superAdmin, name);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([message], (await SettingsApi.ErrorsAsync(response))["name"]);
    }

    [Fact]
    public async Task Create_refuses_a_name_that_exists_ignoring_case()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var name = NewName();
        Assert.Equal(HttpStatusCode.OK, (await CreateAsync(superAdmin, name)).StatusCode);

        var response = await CreateAsync(superAdmin, name.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([RoleMessages.NameTaken], (await SettingsApi.ErrorsAsync(response))["name"]);
    }

    [Fact]
    public async Task Create_discards_grants_left_behind_by_an_earlier_role_of_that_name()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var name = NewName();
        // What a matrix save that raced a delete can leave: grants for a role that no longer exists.
        await factory.WithDbAsync(async db =>
        {
            db.RolePermissions.Add(new RolePermission { RoleName = name, Permission = "teams" });
            db.RolePermissions.Add(new RolePermission { RoleName = name, Permission = "holidays" });
            await db.SaveChangesAsync();
        });

        var response = await CreateAsync(superAdmin, name);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(RolesApi.Of(await response.ReadAsAsync<RolesResponse>(), name));
        Assert.Equal(0, await factory.WithDbAsync(db => db.RolePermissions.CountAsync(r => r.RoleName == name)));
        Assert.Empty(RolesApi.Of(await RolesApi.GetAsync(superAdmin), name));
    }

    // ---- delete ----

    [Fact]
    public async Task Delete_removes_the_role_and_its_grants()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var name = await factory.CreateCustomRoleAsync(null, "teams", "holidays");

        var response = await DeleteAsync(superAdmin, name);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(name, (await response.ReadAsAsync<RolesResponse>()).Roles.Select(r => r.Name));
        Assert.Equal(0, await factory.WithDbAsync(db => db.RolePermissions.CountAsync(r => r.RoleName == name)));

        // A role created again under the same name starts empty: nothing of the old grants survives, not even in the cache.
        var again = await CreateAsync(superAdmin, name);
        Assert.Empty(RolesApi.Of(await again.ReadAsAsync<RolesResponse>(), name));
    }

    [Fact]
    public async Task Delete_that_loses_a_race_is_a_409_and_keeps_the_role_and_its_grants()
    {
        var name = await factory.CreateCustomRoleAsync(null, "teams", "holidays");
        using var stale = StaleRoleManager.Host(factory);
        var client = stale.CreateClient();
        client.DefaultRequestHeaders.Authorization = (await factory.ClientAsync(Roles.SuperAdmin)).DefaultRequestHeaders.Authorization;

        var response = await DeleteAsync(client, name);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(RoleMessages.Conflict, await TitleAsync(response));
        Assert.Equal(["teams", "holidays"], RolesApi.Of(await RolesApi.GetAsync(await factory.ClientAsync(Roles.SuperAdmin)), name));
        Assert.Equal(2, await factory.WithDbAsync(db => db.RolePermissions.CountAsync(r => r.RoleName == name)));
    }

    [Fact]
    public async Task Delete_is_refused_while_accounts_hold_the_role()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var name = await factory.CreateCustomRoleAsync();
        await factory.CreateUserAsync(name);

        var one = await DeleteAsync(superAdmin, name);
        Assert.Equal(HttpStatusCode.Conflict, one.StatusCode);
        Assert.Equal("1 account still has this role. Move it first.", await TitleAsync(one));

        await factory.CreateUserAsync(name);
        var two = await DeleteAsync(superAdmin, name);
        Assert.Equal(HttpStatusCode.Conflict, two.StatusCode);
        Assert.Equal("2 accounts still have this role. Move them first.", await TitleAsync(two));
        Assert.Contains(name, (await RolesApi.GetAsync(superAdmin)).Roles.Select(r => r.Name));
    }

    [Fact]
    public async Task Delete_refuses_a_built_in_role_and_an_unknown_role()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var builtIn = await DeleteAsync(superAdmin, Roles.Member);
        Assert.Equal(HttpStatusCode.BadRequest, builtIn.StatusCode);
        Assert.Equal([RoleMessages.BuiltInDelete], (await SettingsApi.ErrorsAsync(builtIn))["name"]);

        Assert.Equal(HttpStatusCode.NotFound, (await DeleteAsync(superAdmin, NewName())).StatusCode);
        Assert.Contains(Roles.Member, (await RolesApi.GetAsync(superAdmin)).Roles.Select(r => r.Name));
    }
}
