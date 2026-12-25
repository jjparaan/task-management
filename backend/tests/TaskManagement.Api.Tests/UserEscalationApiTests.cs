using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TaskManagement.Application.Users;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Tests;

public class UserEscalationApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<UserDto> FindAsync(HttpClient client, string username) =>
        (await (await client.GetAsync("/api/admin/users")).ReadAsAsync<List<UserDto>>()).Single(u => u.Username == username);

    [Fact]
    public async Task An_account_on_a_role_with_more_access_than_the_caller_cannot_be_managed()
    {
        // Only PM and SuperAdmin hold the Users module, so a role goes beyond the caller only once the PM has lost a module.
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);
        var bossRole = await factory.CreateCustomRoleAsync(null, "teams", "audit");
        var helperRole = await factory.CreateCustomRoleAsync(null, "teams");
        var pm = await factory.ClientAsync(Roles.PM);
        var boss = await factory.CreateUserAsync(bossRole);
        var helper = await factory.CreateUserAsync(helperRole);
        try
        {
            await RolesApi.SetAsync(superAdmin, Roles.PM, "calendar_view", "calendar_manage", "all_teams", "teams", "users");

            var bossAccount = await FindAsync(pm, boss);
            var helperAccount = await FindAsync(pm, helper);

            Assert.False(bossAccount.CanManage);
            Assert.True(helperAccount.CanManage);

            var update = await pm.PutJsonAsync($"/api/admin/users/{bossAccount.Id}", new UpdateUserRequest("Bob", bossRole, false));
            Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
            Assert.Equal("That account has more access than you.", (await update.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
            Assert.Equal(HttpStatusCode.Forbidden,
                (await pm.PostJsonAsync($"/api/admin/users/{bossAccount.Id}/password", new ResetUserPasswordRequest("Brand-new-1!"))).StatusCode);
        }
        finally
        {
            await RolesApi.SetAsync(superAdmin, Roles.PM, "calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "audit");
        }

        Assert.True((await FindAsync(pm, boss)).CanManage); // with every module back, the pm holds all the boss role uses
    }
}
