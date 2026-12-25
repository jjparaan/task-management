using Microsoft.Extensions.Logging.Abstractions;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Application.Users;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Application.Tests.UseCases;

public class AssignableRolesTests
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

    public AssignableRolesTests()
    {
        _identity.RoleNames.AddRange(["Clerk", "Helper", "Boss", "Nobody"]);
        _identity.Users.Add((new UserAccount("lead-id", "sam", "Sam", ["Helper"]), "x"));
    }

    private async Task<string[]> ListAsync(CurrentUser caller) =>
        (await new GetAssignableRoles(_identity, _permissions).ExecuteAsync(caller)).Value;

    [Fact]
    public async Task Someone_other_than_a_superadmin_may_give_only_roles_inside_their_access()
    {
        Assert.Equal(["Clerk", "Helper", "Nobody"], await ListAsync(Clerk));
    }

    [Fact]
    public async Task A_pm_may_not_make_another_pm_and_a_superadmin_may()
    {
        Assert.Equal([Roles.Lead, Roles.Member, "Boss", "Clerk", "Helper", "Nobody"], await ListAsync(PM));
        Assert.Equal([Roles.PM, Roles.Lead, Roles.Member, "Boss", "Clerk", "Helper", "Nobody"], await ListAsync(Root));
    }

    [Theory]
    [InlineData("Boss")]
    [InlineData("PM")]
    [InlineData("SuperAdmin")]
    [InlineData("NoSuchRole")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Creating_an_account_with_a_role_outside_the_list_is_refused(string? role)
    {
        var result = await new CreateUser(_identity, _permissions, TestAudit.Log(), NullLogger<CreateUser>.Instance)
            .ExecuteAsync(new CreateUserRequest("new", "New User", "Passw0rd!", role!), Clerk);

        Assert.Equal(["That role is not available to you."], result.Errors.ToDictionary()["role"]);
        Assert.Single(_identity.Users); // only Sam
    }

    [Fact]
    public async Task Creating_an_account_with_a_custom_role_inside_the_access_works()
    {
        var result = await new CreateUser(_identity, _permissions, TestAudit.Log(), NullLogger<CreateUser>.Instance)
            .ExecuteAsync(new CreateUserRequest("hal", "Hal Helper", "Passw0rd!", "Helper"), Clerk);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Helper"], result.Value.Roles);
    }

    [Fact]
    public async Task Moving_an_account_to_a_role_outside_the_list_is_refused_and_inside_it_works()
    {
        var refused = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("lead-id", new UpdateUserRequest("Sam", "Boss", true), Clerk);
        var allowed = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("lead-id", new UpdateUserRequest("Sam", "Nobody", true), Clerk);

        Assert.Equal(ResultKind.Invalid, refused.Kind);
        Assert.Equal(["That role is not available to you."], refused.Errors.ToDictionary()["role"]);
        Assert.True(allowed.IsSuccess);
        Assert.Equal(["Nobody"], allowed.Value.Roles);
    }
}
