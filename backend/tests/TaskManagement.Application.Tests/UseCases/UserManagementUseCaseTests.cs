using Microsoft.Extensions.Logging.Abstractions;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Application.Users;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Application.Tests.UseCases;

public class UserManagementUseCaseTests
{
    private static readonly CurrentUser PM = new("pm-id", "pm", "PM", [Roles.PM]);
    private static readonly CurrentUser Root = new("root-id", "root", "Root", [Roles.SuperAdmin]);

    private readonly FakeIdentityService _identity = new();
    private readonly FakePermissionStore _permissions = TestGrants.Defaults();

    public UserManagementUseCaseTests()
    {
        _identity.Users.Add((new UserAccount("pm-id", "pm", "PM", [Roles.PM]), "x"));
        _identity.Users.Add((new UserAccount("root-id", "root", "Root", [Roles.SuperAdmin]), "x"));
        _identity.Users.Add((new UserAccount("lead-id", "sam", "Sam Lead", [Roles.Lead]), "x"));
    }

    [Fact]
    public async Task The_list_tells_the_caller_which_accounts_it_may_manage()
    {
        var asPm = (await new ListUsers(_identity, _permissions).ExecuteAsync(PM)).Value.ToDictionary(u => u.Username, u => u.CanManage);
        var asRoot = (await new ListUsers(_identity, _permissions).ExecuteAsync(Root)).Value.ToDictionary(u => u.Username, u => u.CanManage);

        Assert.Equal(new Dictionary<string, bool> { ["pm"] = false, ["sam"] = true }, asPm); // not yourself; no SuperAdmin shown
        Assert.Equal(new Dictionary<string, bool> { ["pm"] = true, ["root"] = false, ["sam"] = true }, asRoot);
    }

    [Fact]
    public async Task A_lead_can_be_renamed_and_moved_to_member()
    {
        var result = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("lead-id", new UpdateUserRequest("  Samuel  ", Roles.Member, true), PM);

        Assert.True(result.IsSuccess);
        Assert.Equal("Samuel", result.Value.FullName);
        Assert.Equal([Roles.Member], result.Value.Roles);
    }

    [Theory]
    [InlineData("", Roles.Lead, "fullName")]
    [InlineData("Sam", Roles.PM, "role")]
    [InlineData("Sam", Roles.SuperAdmin, "role")]
    [InlineData("Sam", "", "role")]
    public async Task An_update_is_validated(string fullName, string role, string field)
    {
        var result = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("lead-id", new UpdateUserRequest(fullName, role, true), PM);

        Assert.Equal(ResultKind.Invalid, result.Kind);
        Assert.Contains(field, result.Errors.ToDictionary().Keys);
        Assert.Equal(Roles.Lead, _identity.Users.Single(u => u.Account.Id == "lead-id").Account.Roles.Single());
    }

    [Fact]
    public async Task Nobody_manages_their_own_account()
    {
        var update = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("pm-id", new UpdateUserRequest("PM", Roles.PM, false), PM);
        var reset = await new ResetUserPassword(_identity, _permissions, TestAudit.Log(), NullLogger<ResetUserPassword>.Instance).ExecuteAsync("pm-id", new ResetUserPasswordRequest("Passw0rd!"), PM);

        Assert.Equal(ResultKind.Forbidden, update.Kind);
        Assert.Equal(ResultKind.Forbidden, reset.Kind);
        Assert.Empty(_identity.PasswordResets);
    }

    [Fact]
    public async Task A_pm_account_is_managed_only_by_a_superadmin_who_may_also_change_its_role()
    {
        _identity.Users.Add((new UserAccount("owner2-id", "owner2", "Second PM", [Roles.PM]), "x"));

        var byPm = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("owner2-id", new UpdateUserRequest("Second", Roles.PM, false), PM);
        var demote = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("owner2-id", new UpdateUserRequest("Second", Roles.Lead, true), Root);
        var promote = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("owner2-id", new UpdateUserRequest("Second", Roles.PM, true), Root);

        Assert.Equal(ResultKind.Forbidden, byPm.Kind);
        Assert.Equal([Roles.Lead], demote.Value.Roles);
        Assert.Equal([Roles.PM], promote.Value.Roles);
    }

    [Fact]
    public async Task A_superadmin_account_is_invisible_to_the_pm_and_never_changed()
    {
        var byPm = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("root-id", new UpdateUserRequest("Root", Roles.Lead, false), PM);
        var byRoot = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("root-id", new UpdateUserRequest("Root", Roles.Lead, false), Root);

        Assert.Equal(ResultKind.NotFound, byPm.Kind);
        Assert.Equal(ResultKind.Forbidden, byRoot.Kind);
    }

    [Fact]
    public async Task An_unknown_account_is_not_found()
    {
        var update = await TestUsers.Update(_identity, _permissions, TestAudit.Log()).ExecuteAsync("nope", new UpdateUserRequest("X", Roles.Lead, true), PM);
        var reset = await new ResetUserPassword(_identity, _permissions, TestAudit.Log(), NullLogger<ResetUserPassword>.Instance).ExecuteAsync("nope", new ResetUserPasswordRequest("Passw0rd!"), PM);

        Assert.Equal(ResultKind.NotFound, update.Kind);
        Assert.Equal(ResultKind.NotFound, reset.Kind);
    }

    [Fact]
    public async Task A_password_reset_goes_to_the_store_and_reports_its_rules_on_the_new_password()
    {
        var ok = await new ResetUserPassword(_identity, _permissions, TestAudit.Log(), NullLogger<ResetUserPassword>.Instance).ExecuteAsync("lead-id", new ResetUserPasswordRequest("Passw0rd!"), PM);
        _identity.NextResetFailures.Add(new IdentityFailure("PasswordTooShort", "Too short."));
        var weak = await new ResetUserPassword(_identity, _permissions, TestAudit.Log(), NullLogger<ResetUserPassword>.Instance).ExecuteAsync("lead-id", new ResetUserPasswordRequest("x"), PM);
        var empty = await new ResetUserPassword(_identity, _permissions, TestAudit.Log(), NullLogger<ResetUserPassword>.Instance).ExecuteAsync("lead-id", new ResetUserPasswordRequest(""), PM);

        Assert.True(ok.IsSuccess);
        Assert.Equal([("lead-id", "Passw0rd!")], _identity.PasswordResets);
        Assert.Equal(["Too short."], weak.Errors.ToDictionary()["newPassword"]);
        Assert.Equal(["Password is required."], empty.Errors.ToDictionary()["newPassword"]);
    }

    private void Lock(string id)
    {
        var index = _identity.Users.FindIndex(u => u.Account.Id == id);
        _identity.Users[index] = (_identity.Users[index].Account with { IsLockedOut = true }, _identity.Users[index].Password);
    }

    [Fact]
    public async Task Only_a_superadmin_sees_the_unlock_right_and_can_unlock()
    {
        Lock("lead-id");

        var asPm = (await new ListUsers(_identity, _permissions).ExecuteAsync(PM)).Value.Single(u => u.Username == "sam");
        var asRoot = (await new ListUsers(_identity, _permissions).ExecuteAsync(Root)).Value.Single(u => u.Username == "sam");
        var refused = await new UnlockUser(_identity, _permissions, TestAudit.Log(), NullLogger<UnlockUser>.Instance).ExecuteAsync("lead-id", PM);
        var unlocked = await new UnlockUser(_identity, _permissions, TestAudit.Log(), NullLogger<UnlockUser>.Instance).ExecuteAsync("lead-id", Root);

        Assert.True(asPm.IsLocked);
        Assert.False(asPm.CanUnlock);
        Assert.True(asRoot.CanUnlock);
        Assert.Equal(ResultKind.Forbidden, refused.Kind);
        Assert.Equal("Only a SuperAdmin can unlock accounts.", refused.Message);
        Assert.True(unlocked.IsSuccess);
        Assert.False(unlocked.Value.IsLocked);
        Assert.False(_identity.Users.Single(u => u.Account.Id == "lead-id").Account.IsLockedOut);
    }

    [Fact]
    public async Task Unlocking_an_unknown_account_is_not_found_and_a_superadmin_cannot_unlock_themselves()
    {
        var unknown = await new UnlockUser(_identity, _permissions, TestAudit.Log(), NullLogger<UnlockUser>.Instance).ExecuteAsync("nope", Root);
        var self = await new UnlockUser(_identity, _permissions, TestAudit.Log(), NullLogger<UnlockUser>.Instance).ExecuteAsync("root-id", Root);

        Assert.Equal(ResultKind.NotFound, unknown.Kind);
        Assert.Equal(ResultKind.Forbidden, self.Kind);
    }

    [Fact]
    public async Task A_superadmin_account_is_not_found_for_a_pm_trying_to_unlock_it()
    {
        Lock("root-id");

        var result = await new UnlockUser(_identity, _permissions, TestAudit.Log(), NullLogger<UnlockUser>.Instance).ExecuteAsync("root-id", PM);

        Assert.Equal(ResultKind.NotFound, result.Kind);
    }
}
