using System.Net;
using TaskManagement.Application.Users;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Tests;

public class UserRolesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/admin/users/roles";

    private static async Task<string[]> NamesAsync(HttpClient client) => await (await client.GetAsync(Url)).ReadAsAsync<string[]>();

    [Fact]
    public async Task The_list_needs_the_users_module()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await factory.ClientAsync(Roles.Lead)).GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await factory.ClientAsync(Roles.Member)).GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task The_pm_is_offered_lead_member_and_every_custom_role_within_their_modules()
    {
        var inside = await factory.CreateCustomRoleAsync(null, "teams", "audit");
        var outside = await factory.CreateCustomRoleAsync(null, "teams", "system_config"); // a stale grant: it grants nothing, so it never counts
        var pm = await factory.ClientAsync(Roles.PM);

        var names = await NamesAsync(pm);

        Assert.Equal([Roles.Lead, Roles.Member], names.Take(2));
        Assert.Contains(inside, names);
        Assert.Contains(outside, names);
        Assert.DoesNotContain(Roles.PM, names);
        Assert.DoesNotContain(Roles.SuperAdmin, names);
    }

    [Fact]
    public async Task A_role_beyond_the_callers_modules_is_not_offered_and_cannot_be_given()
    {
        // Only PM and SuperAdmin can hold the Users module, so a role goes beyond the caller only once the PM has lost a module.
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var bossRole = await factory.CreateCustomRoleAsync(null, "teams", "audit");
        var pm = await factory.ClientAsync(Roles.PM);
        try
        {
            await RolesApi.SetAsync(superAdmin, Roles.PM, "calendar_view", "calendar_manage", "all_teams", "teams", "users");

            var names = await NamesAsync(pm);

            Assert.DoesNotContain(bossRole, names);
            var refused = await pm.PostJsonAsync("/api/admin/users",
                new CreateUserRequest("boss" + Guid.NewGuid().ToString("N")[..8], "Bob Boss", "Passw0rd!test", bossRole));
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(["That role is not available to you."], (await SettingsApi.ErrorsAsync(refused))["role"]);
        }
        finally
        {
            await RolesApi.SetAsync(superAdmin, Roles.PM, "calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "audit");
        }

        var created = await superAdmin.PostJsonAsync("/api/admin/users",
            new CreateUserRequest("boss" + Guid.NewGuid().ToString("N")[..8], "Bob Boss", "Passw0rd!test", bossRole));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
    }
}
