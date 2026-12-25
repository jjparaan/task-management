using System.Net;
using System.Net.Http.Headers;
using System.Text;
using TaskManagement.Application.Auth;
using TaskManagement.Application.Users;
using TaskManagement.Domain.Auth;
using TaskManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace TaskManagement.Api.Tests;

/// <summary>Editing accounts: name, role, deactivation and password reset, and what each does to the person's sign-in.</summary>
public class UserManagementTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed record Session(HttpClient Client, string Username, string AccessToken);

    private async Task<Session?> SignInAsync(string username, string? password = null)
    {
        var client = factory.CreateClient();
        var response = await client.PostJsonAsync("/api/auth/login", new { username, password = password ?? ApiFactory.Password });
        if (response.StatusCode != HttpStatusCode.OK) return null;
        var login = await response.ReadAsAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return new Session(client, username, login.AccessToken);
    }

    private async Task<(Session Person, string Id)> NewPersonAsync(HttpClient admin, string role = Roles.Lead)
    {
        var username = await factory.CreateUserAsync(role);
        var person = (await SignInAsync(username))!;
        var list = await (await admin.GetAsync("/api/admin/users")).ReadAsAsync<List<UserDto>>();
        return (person, list.Single(u => u.Username == username).Id);
    }

    private static Task<HttpResponseMessage> UpdateAsync(HttpClient admin, string id, string fullName, string role, bool isActive) =>
        admin.PutJsonAsync($"/api/admin/users/{id}", new UpdateUserRequest(fullName, role, isActive));

    private static Task<HttpResponseMessage> ResetAsync(HttpClient admin, string id, string newPassword) =>
        admin.PostJsonAsync($"/api/admin/users/{id}/password", new ResetUserPasswordRequest(newPassword));

    [Fact]
    public async Task The_list_shows_status_and_which_accounts_the_caller_can_manage()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (_, leadId) = await NewPersonAsync(pm);

        var users = await (await pm.GetAsync("/api/admin/users")).ReadAsAsync<List<UserDto>>();

        var lead = users.Single(u => u.Id == leadId);
        Assert.True(lead.IsActive);
        Assert.True(lead.CanManage);
        Assert.False(users.Single(u => u.Username == ApiFactory.PmUsername).CanManage); // yourself
        Assert.DoesNotContain(users, u => u.Roles.Contains(Roles.SuperAdmin));
    }

    [Fact]
    public async Task The_name_and_role_can_be_changed_and_the_persons_session_ends_when_the_role_changes()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (person, id) = await NewPersonAsync(pm, Roles.Lead);
        Assert.Equal(HttpStatusCode.OK, (await person.Client.GetAsync("/api/auth/me")).StatusCode);

        var response = await UpdateAsync(pm, id, "  Renamed Person ", Roles.Member, true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadAsAsync<UserDto>();
        Assert.Equal("Renamed Person", updated.FullName);
        Assert.Equal(new[] { Roles.Member }, updated.Roles);
        // The old token still has the Lead role and the old stamp: it is refused, and a new sign-in gets the new role.
        Assert.Equal(HttpStatusCode.Unauthorized, (await person.Client.GetAsync("/api/auth/me")).StatusCode);
        var again = (await SignInAsync(person.Username))!;
        Assert.Equal([Roles.Member], (await (await again.Client.GetAsync("/api/auth/me")).ReadAsAsync<MeResponse>()).Roles);
    }

    [Fact]
    public async Task Renaming_without_changing_the_role_or_status_keeps_the_session()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (person, id) = await NewPersonAsync(pm);

        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(pm, id, "Only A New Name", Roles.Lead, true)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await person.Client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task A_deactivated_account_is_signed_out_at_once_cannot_sign_in_and_can_be_reactivated()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (person, id) = await NewPersonAsync(pm);

        var off = await UpdateAsync(pm, id, "Test Lead", Roles.Lead, false);

        Assert.False((await off.ReadAsAsync<UserDto>()).IsActive);
        Assert.Equal(HttpStatusCode.Unauthorized, (await person.Client.GetAsync("/api/auth/me")).StatusCode);
        var refused = await factory.CreateClient().PostJsonAsync("/api/auth/login",
            new { username = person.Username, password = ApiFactory.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode); // the same answer as for a wrong password
        var listed = (await (await pm.GetAsync("/api/admin/users")).ReadAsAsync<List<UserDto>>()).Single(u => u.Id == id);
        Assert.False(listed.IsActive);

        await UpdateAsync(pm, id, "Test Lead", Roles.Lead, true);

        Assert.NotNull(await SignInAsync(person.Username));
    }

    [Fact]
    public async Task A_password_reset_ends_the_old_session_and_the_old_password()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (person, id) = await NewPersonAsync(pm);

        var response = await ResetAsync(pm, id, "Brand-new-1!");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await person.Client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Null(await SignInAsync(person.Username, ApiFactory.Password));
        Assert.NotNull(await SignInAsync(person.Username, "Brand-new-1!"));
    }

    private async Task<UserDto> ListedAsync(HttpClient admin, string id) =>
        (await (await admin.GetAsync("/api/admin/users")).ReadAsAsync<List<UserDto>>()).Single(u => u.Id == id);

    [Fact]
    public async Task Three_wrong_passwords_in_a_row_lock_the_account_even_for_the_right_password()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (person, id) = await NewPersonAsync(pm);

        await SignInAsync(person.Username, "wrong-password");
        await SignInAsync(person.Username, "wrong-password");
        Assert.False((await ListedAsync(pm, id)).IsLocked); // two is not enough

        await SignInAsync(person.Username, "wrong-password");

        Assert.True((await ListedAsync(pm, id)).IsLocked);
        Assert.Null(await SignInAsync(person.Username, ApiFactory.Password));
    }

    [Fact]
    public async Task A_good_sign_in_starts_the_count_again()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (person, id) = await NewPersonAsync(pm);

        await SignInAsync(person.Username, "wrong-password");
        await SignInAsync(person.Username, "wrong-password");
        Assert.NotNull(await SignInAsync(person.Username)); // resets the count
        await SignInAsync(person.Username, "wrong-password");
        await SignInAsync(person.Username, "wrong-password");

        Assert.False((await ListedAsync(pm, id)).IsLocked);
        Assert.NotNull(await SignInAsync(person.Username));
    }

    [Fact]
    public async Task Only_a_superadmin_can_unlock_a_locked_account_and_a_password_reset_does_not()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var root = await factory.ClientAsync(Roles.SuperAdmin);
        var (person, id) = await NewPersonAsync(pm);
        for (var i = 0; i < 3; i++) await SignInAsync(person.Username, "wrong-password");

        var asPm = await ListedAsync(pm, id);
        var asRoot = await ListedAsync(root, id);
        Assert.True(asPm.IsLocked);
        Assert.False(asPm.CanUnlock);
        Assert.True(asRoot.CanUnlock);
        Assert.Equal(HttpStatusCode.Forbidden, (await pm.PostAsync($"/api/admin/users/{id}/unlock", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(pm, id, "Brand-new-1!")).StatusCode);
        Assert.Null(await SignInAsync(person.Username, "Brand-new-1!")); // still locked

        var unlocked = await root.PostAsync($"/api/admin/users/{id}/unlock", null);

        Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);
        Assert.False((await unlocked.ReadAsAsync<UserDto>()).IsLocked);
        Assert.NotNull(await SignInAsync(person.Username, "Brand-new-1!"));
        // The failed-attempt count was cleared too: two more wrong passwords do not lock it again.
        await SignInAsync(person.Username, "wrong-password");
        await SignInAsync(person.Username, "wrong-password");
        Assert.NotNull(await SignInAsync(person.Username, "Brand-new-1!"));
    }

    [Fact]
    public async Task A_locked_superadmin_unlocks_itself_after_a_while_because_nobody_can_unlock_it()
    {
        var username = await factory.CreateUserAsync(Roles.SuperAdmin);
        for (var i = 0; i < 3; i++) await SignInAsync(username, "wrong-password");

        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var end = (await manager.FindByNameAsync(username))!.LockoutEnd!.Value;

        Assert.True(end > DateTimeOffset.UtcNow);
        Assert.True(end < DateTimeOffset.UtcNow.AddHours(1)); // minutes, not the indefinite lock other accounts get
        Assert.Null(await SignInAsync(username));
    }

    [Fact]
    public async Task Unlocking_needs_the_users_permission_and_an_existing_account_and_not_yourself()
    {
        var root = await factory.ClientAsync(Roles.SuperAdmin);
        var lead = await factory.ClientAsync(Roles.Lead);
        var rootId = (await (await root.GetAsync("/api/auth/me")).ReadAsAsync<MeResponse>()).Id;

        Assert.Equal(HttpStatusCode.NotFound, (await root.PostAsync("/api/admin/users/no-such-id/unlock", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await root.PostAsync($"/api/admin/users/{rootId}/unlock", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await lead.PostAsync("/api/admin/users/no-such-id/unlock", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsync("/api/admin/users/x/unlock", null)).StatusCode);
    }

    [Fact]
    public async Task A_refused_new_password_leaves_the_account_untouched()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (person, id) = await NewPersonAsync(pm);

        var weak = await ResetAsync(pm, id, "short");
        var empty = await ResetAsync(pm, id, "");

        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Contains("\"newPassword\"", await weak.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await person.Client.GetAsync("/api/auth/me")).StatusCode); // session kept
        Assert.NotNull(await SignInAsync(person.Username, ApiFactory.Password)); // old password still works
    }

    [Fact]
    public async Task Updates_are_validated_and_the_pm_role_is_not_assignable()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (_, id) = await NewPersonAsync(pm);

        foreach (var (name, role, field) in new[] { ("", Roles.Lead, "fullName"), ("Sam", Roles.PM, "role"), ("Sam", Roles.SuperAdmin, "role") })
        {
            var response = await UpdateAsync(pm, id, name, role, true);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Nobody_can_change_their_own_account_here()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var me = await (await pm.GetAsync("/api/auth/me")).ReadAsAsync<MeResponse>();

        Assert.Equal(HttpStatusCode.Forbidden, (await UpdateAsync(pm, me.Id, "Me", Roles.PM, false)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ResetAsync(pm, me.Id, "Brand-new-1!")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await pm.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task The_pm_cannot_see_or_change_a_superadmin_and_a_superadmin_cannot_be_changed_by_anyone()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var root = await factory.ClientAsync(Roles.SuperAdmin);
        var rootId = (await (await root.GetAsync("/api/auth/me")).ReadAsAsync<MeResponse>()).Id;

        Assert.Equal(HttpStatusCode.NotFound, (await UpdateAsync(pm, rootId, "Root", Roles.Lead, false)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ResetAsync(pm, rootId, "Brand-new-1!")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UpdateAsync(root, rootId, "Root", Roles.Lead, false)).StatusCode);
    }

    [Fact]
    public async Task A_pm_account_is_managed_by_a_superadmin_only_who_may_also_change_its_role()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var root = await factory.ClientAsync(Roles.SuperAdmin);
        var secondPm = await factory.CreateUserAsync(Roles.PM);
        var id = (await (await root.GetAsync("/api/admin/users")).ReadAsAsync<List<UserDto>>()).Single(u => u.Username == secondPm).Id;

        Assert.Equal(HttpStatusCode.Forbidden, (await UpdateAsync(pm, id, "Second", Roles.PM, false)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(root, id, "Second", Roles.Lead, true)).StatusCode);
        var renamed = await UpdateAsync(root, id, "Second PM", Roles.PM, true);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        var listed = (await (await pm.GetAsync("/api/admin/users")).ReadAsAsync<List<UserDto>>()).Single(u => u.Id == id);
        Assert.False(listed.CanManage);
    }

    [Fact]
    public async Task An_unknown_account_is_not_found_and_the_endpoints_need_the_users_permission()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var lead = await factory.ClientAsync(Roles.Lead);

        Assert.Equal(HttpStatusCode.NotFound, (await UpdateAsync(pm, "no-such-id", "X", Roles.Lead, true)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ResetAsync(pm, "no-such-id", "Brand-new-1!")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UpdateAsync(lead, "no-such-id", "X", Roles.Lead, true)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ResetAsync(lead, "no-such-id", "Brand-new-1!")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await UpdateAsync(factory.CreateClient(), "x", "X", Roles.Lead, true)).StatusCode);
    }

    [Fact]
    public async Task A_correctly_signed_token_without_the_session_stamp_is_refused()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var (_, id) = await NewPersonAsync(pm);

        // What a token issued before the stamp check existed looks like: valid signature, no "stamp" claim.
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "task-management-tests",
            Audience = "task-management-tests",
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ApiFactory.SigningKey)),
                SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object> { ["sub"] = id, ["username"] = "x", ["name"] = "x", ["role"] = new[] { Roles.Lead } },
        });
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }
}
