using Microsoft.Extensions.Logging.Abstractions;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Application.Users;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Application.Tests.UseCases;

/// <summary>A Users-module holder manages an account on a custom role only within their own access.</summary>
public class UserEscalationTests
{
    private static readonly CurrentUser Clerk = new("clerk-id", "clerk", "Clerk", ["Clerk"]);
    private static readonly CurrentUser PM = new("pm-id", "pm", "PM", [Roles.PM]);
    private static readonly CurrentUser Root = new("root-id", "root", "Root", [Roles.SuperAdmin]);

    private readonly FakeIdentityService _identity = new();
    private readonly FakePermissionStore _permissions = TestGrants.Defaults(new()
    {
        ["Clerk"] = [Permissions.Teams, Permissions.Users],
        ["Helper"] = [Permissions.Teams],
        ["Boss"] = [Permissions.Teams, Permissions.Audit],
        ["Nobody"] = [],
    });

    public UserEscalationTests()
    {
        _identity.RoleNames.AddRange(["Clerk", "Helper", "Boss", "Nobody"]);
        _identity.Users.Add((new UserAccount("clerk-id", "clerk", "Clerk", ["Clerk"]), "x"));
        _identity.Users.Add((new UserAccount("pm-id", "pm", "PM", [Roles.PM]), "x"));
        _identity.Users.Add((new UserAccount("root-id", "root", "Root", [Roles.SuperAdmin]), "x"));
        _identity.Users.Add((new UserAccount("helper-id", "helen", "Helen Helper", ["Helper"]), "x"));
        _identity.Users.Add((new UserAccount("boss-id", "bob", "Bob Boss", ["Boss"]), "x"));
        _identity.Users.Add((new UserAccount("nobody-id", "nia", "Nia Nobody", ["Nobody"]), "x"));
        _identity.Users.Add((new UserAccount("lead-id", "sam", "Sam Lead", [Roles.Lead]), "x"));
        _identity.Users.Add((new UserAccount("member-id", "ivy", "Ivy Member", [Roles.Member]), "x"));
    }

    private async Task<Dictionary<string, bool>> CanManageAsync(CurrentUser caller) =>
        (await new ListUsers(_identity, _permissions).ExecuteAsync(caller)).Value.ToDictionary(u => u.Username, u => u.CanManage);

    [Fact]
    public async Task A_users_holder_manages_custom_roles_inside_their_own_access_only()
    {
        var asClerk = await CanManageAsync(Clerk);

        Assert.True(asClerk["helen"]);   // teams is one of the clerk's modules
        Assert.True(asClerk["nia"]);     // a role with no modules is always inside
        Assert.False(asClerk["bob"]);    // audit is not a clerk module
        Assert.False(asClerk["sam"]);    // the calendar is not a clerk module, so neither built-in role is inside
        Assert.False(asClerk["ivy"]);
        Assert.False(asClerk["pm"]);  // PM stays SuperAdmin-only
        Assert.False(asClerk["clerk"]);  // yourself
    }

    [Fact]
    public async Task The_pm_holds_every_module_those_roles_use_and_a_superadmin_is_unrestricted()
    {
        var asPm = await CanManageAsync(PM);
        var asRoot = await CanManageAsync(Root);

        Assert.True(asPm["bob"]);
        Assert.True(asPm["helen"]);
        Assert.True(asRoot["bob"]);
    }

    [Fact]
    public async Task A_lead_given_a_module_the_pm_lacks_is_out_of_the_pms_reach()
    {
        var permissions = TestGrants.Defaults(new()
        {
            [Roles.PM] = [Permissions.CalendarView, Permissions.CalendarManage, Permissions.Users],
            [Roles.Lead] = [Permissions.CalendarView, Permissions.CalendarManage, Permissions.Audit],
        });

        var users = (await new ListUsers(_identity, permissions).ExecuteAsync(PM)).Value;

        Assert.False(users.Single(u => u.Username == "sam").CanManage);
        Assert.True(users.Single(u => u.Username == "ivy").CanManage);
    }

    [Fact]
    public async Task Editing_or_resetting_an_account_beyond_your_access_is_forbidden_with_a_reason()
    {
        var update = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("boss-id", new UpdateUserRequest("Bob", "Boss", false), Clerk);
        var reset = await new ResetUserPassword(_identity, _permissions, TestAudit.Log(), NullLogger<ResetUserPassword>.Instance).ExecuteAsync("boss-id", new ResetUserPasswordRequest("Passw0rd!"), Clerk);

        Assert.Equal(ResultKind.Forbidden, update.Kind);
        Assert.Equal("That account has more access than you.", update.Message);
        Assert.Equal(ResultKind.Forbidden, reset.Kind);
        Assert.Empty(_identity.PasswordResets);
    }

    [Fact]
    public async Task The_account_beyond_your_access_stays_visible_in_the_list()
    {
        var users = (await new ListUsers(_identity, _permissions).ExecuteAsync(Clerk)).Value;

        Assert.Contains(users, u => u.Username == "bob");
    }
}
