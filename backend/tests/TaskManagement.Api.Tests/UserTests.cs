using System.Net;
using TaskManagement.Application.Users;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Tests;

public class UserTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CreateUserRequest NewUser(string role = Roles.Lead) =>
        new($"new-{Guid.NewGuid():N}", "New Person", "Str0ng!pass", role);

    [Fact]
    public async Task Pm_can_create_a_lead_user_who_can_then_log_in()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var request = NewUser(Roles.Lead);

        var response = await pm.PostJsonAsync("/api/admin/users", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadAsAsync<UserDto>();
        Assert.Equal(request.Username, created.Username);
        Assert.Equal(new[] { Roles.Lead }, created.Roles);

        var login = await factory.CreateClient().PostJsonAsync("/api/auth/login",
            new { username = request.Username, password = request.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Creating_a_user_with_the_pm_role_is_rejected()
    {
        var pm = await factory.ClientAsync(Roles.PM);

        var response = await pm.PostJsonAsync("/api/admin/users", NewUser(Roles.PM));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("role", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Duplicate_username_is_rejected()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var request = NewUser();
        await pm.PostJsonAsync("/api/admin/users", request);

        var response = await pm.PostJsonAsync("/api/admin/users", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("username", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Username_differing_only_by_case_is_a_duplicate()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var request = NewUser() with { Username = $"Casey-{Guid.NewGuid():N}" };
        Assert.Equal(HttpStatusCode.Created, (await pm.PostJsonAsync("/api/admin/users", request)).StatusCode);

        var other = request with { Username = request.Username.ToLowerInvariant() };
        var response = await pm.PostJsonAsync("/api/admin/users", other);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.GetProperty("errors").TryGetProperty("username", out _));
    }

    [Fact]
    public async Task Created_user_can_log_in_with_a_different_casing_of_the_username()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var request = NewUser() with { Username = $"Mixed-{Guid.NewGuid():N}" };
        await pm.PostJsonAsync("/api/admin/users", request);

        var login = await factory.CreateClient().PostJsonAsync("/api/auth/login",
            new { username = request.Username.ToUpperInvariant(), password = request.Password });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("slash/name")]
    [InlineData("semi;colon")]
    [InlineData("josé")]
    public async Task Invalid_username_characters_are_rejected(string username)
    {
        var pm = await factory.ClientAsync(Roles.PM);

        var response = await pm.PostJsonAsync("/api/admin/users", NewUser() with { Username = username });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.GetProperty("errors").TryGetProperty("username", out _));
    }

    [Fact]
    public async Task Missing_username_is_rejected()
    {
        var pm = await factory.ClientAsync(Roles.PM);

        var response = await pm.PostJsonAsync("/api/admin/users", NewUser() with { Username = "  " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("username", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Weak_password_is_rejected()
    {
        var pm = await factory.ClientAsync(Roles.PM);

        var response = await pm.PostJsonAsync("/api/admin/users", NewUser() with { Password = "short" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("password", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Pm_can_list_users()
    {
        var pm = await factory.ClientAsync(Roles.PM);
        var request = NewUser(Roles.Member);
        await pm.PostJsonAsync("/api/admin/users", request);

        var response = await pm.GetAsync("/api/admin/users");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var users = await response.ReadAsAsync<List<UserDto>>();
        Assert.Contains(users, u => u.Username == request.Username && u.Roles.Contains(Roles.Member));
        Assert.Contains(users, u => u.Username == ApiFactory.PmUsername);
    }

    [Fact]
    public async Task The_pm_does_not_see_superadmin_accounts_in_the_list()
    {
        var pm = await factory.ClientAsync(Roles.PM);

        var users = await (await pm.GetAsync("/api/admin/users")).ReadAsAsync<List<UserDto>>();

        Assert.DoesNotContain(users, u => u.Roles.Contains(Roles.SuperAdmin));
        Assert.DoesNotContain(users, u => u.Username == ApiFactory.SuperAdminUsername);
        Assert.Contains(users, u => u.Username == ApiFactory.PmUsername);
    }

    [Fact]
    public async Task A_superadmin_sees_every_account_including_superadmins()
    {
        var superAdmin = await factory.ClientAsync(Roles.SuperAdmin);

        var users = await (await superAdmin.GetAsync("/api/admin/users")).ReadAsAsync<List<UserDto>>();

        Assert.Contains(users, u => u.Username == ApiFactory.SuperAdminUsername && u.Roles.Contains(Roles.SuperAdmin));
        Assert.Contains(users, u => u.Username == ApiFactory.PmUsername);
    }

    [Theory]
    [InlineData(Roles.Lead)]
    [InlineData(Roles.Member)]
    public async Task Non_pms_are_forbidden(string role)
    {
        var client = await factory.ClientAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostJsonAsync("/api/admin/users", NewUser())).StatusCode);
    }

    [Fact]
    public async Task Anonymous_requests_are_unauthorized()
    {
        var response = await factory.CreateClient().GetAsync("/api/admin/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
