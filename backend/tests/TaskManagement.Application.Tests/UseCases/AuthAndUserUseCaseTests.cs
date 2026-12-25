using Microsoft.Extensions.Logging.Abstractions;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Auth;
using TaskManagement.Application.Common;
using TaskManagement.Application.Users;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Application.Tests.UseCases;

public class LoginTests
{
    private readonly FakeIdentityService _identity = new();
    private readonly FakePermissionStore _permissions = new(new() { [Roles.Lead] = [Permissions.Teams, Permissions.Holidays] });

    private Login NewLogin() => new(_identity, new FakeTokenService(), _permissions, TestAudit.Log(), NullLogger<Login>.Instance);

    [Fact]
    public async Task Blank_credentials_are_a_validation_error_and_never_reach_the_store()
    {
        var result = await NewLogin().ExecuteAsync(new LoginRequest(" ", ""));

        Assert.Equal(ResultKind.Invalid, result.Kind);
        Assert.Equal(["username", "password"], result.Errors.ToDictionary().Keys);
        Assert.Equal(0, _identity.CheckCalls);
    }

    [Fact]
    public async Task Wrong_credentials_are_unauthorized_with_one_generic_message()
    {
        var result = await NewLogin().ExecuteAsync(new LoginRequest("nobody", "x"));

        Assert.Equal(ResultKind.Unauthorized, result.Kind);
        Assert.Equal("Invalid username or password.", result.Message);
    }

    [Fact]
    public async Task A_locked_account_is_told_it_is_locked_even_with_the_right_password()
    {
        _identity.Users.Add((new UserAccount("1", "lead", "Sam Lead", [Roles.Lead], IsLockedOut: true), "Passw0rd!"));

        var right = await NewLogin().ExecuteAsync(new LoginRequest("lead", "Passw0rd!"));
        var wrong = await NewLogin().ExecuteAsync(new LoginRequest("lead", "nope"));

        foreach (var result in new[] { right, wrong })
        {
            Assert.Equal(ResultKind.Forbidden, result.Kind);
            Assert.Equal(Login.AccountLockedMessage, result.Message);
        }
    }

    [Fact]
    public async Task A_good_login_returns_the_token_roles_and_current_permissions_with_the_username_trimmed()
    {
        _identity.Users.Add((new UserAccount("1", "lead", "Sam Lead", [Roles.Lead]), "Passw0rd!"));

        var result = await NewLogin().ExecuteAsync(new LoginRequest("  lead ", "Passw0rd!"));

        Assert.True(result.IsSuccess);
        Assert.Equal("token-for-lead", result.Value.AccessToken);
        Assert.Equal([Roles.Lead], result.Value.Roles);
        Assert.Equal([Permissions.Teams, Permissions.Holidays], result.Value.Permissions);
    }
}

public class GetMeTests
{
    [Fact]
    public void Permissions_come_from_the_store_and_a_missing_name_becomes_empty()
    {
        var me = new GetMe(new FakePermissionStore(new() { [Roles.Member] = [Permissions.CalendarView] }))
            .Execute(new CurrentUser("id-1", "ivy", null, [Roles.Member]));

        Assert.Equal(new[] { Permissions.CalendarView }, me.Value.Permissions);
        Assert.Equal("", me.Value.FullName);
    }
}

public class UserUseCaseTests
{
    private readonly FakeIdentityService _identity = new();
    private readonly FakePermissionStore _permissions = TestGrants.Defaults();
    private static readonly CurrentUser PM = new("pm-id", "pm", "PM", [Roles.PM]);

    [Fact]
    public async Task Superadmin_accounts_are_hidden_from_everyone_but_a_superadmin()
    {
        _identity.Users.Add((new UserAccount("1", "root", "Root", [Roles.SuperAdmin]), "x"));
        _identity.Users.Add((new UserAccount("2", "pm", "PM", [Roles.PM]), "x"));
        var list = new ListUsers(_identity, _permissions);

        var asPm = await list.ExecuteAsync(new CurrentUser("2", "pm", "PM", [Roles.PM]));
        var asRoot = await list.ExecuteAsync(new CurrentUser("1", "root", "Root", [Roles.SuperAdmin]));

        Assert.Equal(["pm"], asPm.Value.Select(u => u.Username));
        Assert.Equal(["pm", "root"], asRoot.Value.Select(u => u.Username));
    }

    [Theory]
    [InlineData("PM")]
    [InlineData("SuperAdmin")]
    [InlineData(null)]
    public async Task Only_lead_and_member_accounts_can_be_created(string? role)
    {
        var result = await new CreateUser(_identity, _permissions, TestAudit.Log(), NullLogger<CreateUser>.Instance).ExecuteAsync(new CreateUserRequest("new", "New User", "Passw0rd!", role!), PM);

        Assert.Equal(["That role is not available to you."],result.Errors.ToDictionary()["role"]);
        Assert.Empty(_identity.Users);
    }

    [Fact]
    public async Task Store_failures_are_reported_on_password_or_username_by_their_code()
    {
        _identity.NextCreateFailures.Add(new IdentityFailure("PasswordTooShort", "Too short."));
        _identity.NextCreateFailures.Add(new IdentityFailure("DuplicateUserName", "Taken."));

        var result = await new CreateUser(_identity, _permissions, TestAudit.Log(), NullLogger<CreateUser>.Instance).ExecuteAsync(new CreateUserRequest("new", "New", "x", Roles.Lead), PM);

        var errors = result.Errors.ToDictionary();
        Assert.Equal(["Too short."], errors["password"]);
        Assert.Equal(["Taken."], errors["username"]);
    }

    [Fact]
    public async Task A_created_user_is_returned_trimmed_with_its_one_role()
    {
        var result = await new CreateUser(_identity, _permissions, TestAudit.Log(), NullLogger<CreateUser>.Instance).ExecuteAsync(new CreateUserRequest("  ana ", " Ana Lopez ", "Passw0rd!", Roles.Member), PM);

        Assert.Equal(("ana", "Ana Lopez"), (result.Value.Username, result.Value.FullName));
        Assert.Equal([Roles.Member], result.Value.Roles);
    }
}
