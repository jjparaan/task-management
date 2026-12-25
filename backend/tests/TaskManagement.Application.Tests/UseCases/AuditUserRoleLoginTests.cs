using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Auth;
using TaskManagement.Application.Common;
using TaskManagement.Application.Rbac;
using TaskManagement.Application.Users;
using TaskManagement.Domain.Auth;
using Microsoft.Extensions.Logging.Abstractions;

namespace TaskManagement.Application.Tests.UseCases;

/// <summary>
/// The entries that user, role and sign-in use cases hand to the audit log, and what happens when the log cannot save: the
/// account change that was already saved stands and the caller still gets its success.
/// </summary>
public class AuditUserRoleLoginTests
{
    private readonly FakeIdentityService _identity = new();
    private readonly FakePermissionStore _permissions = TestGrants.Defaults();
    private readonly FakeAppDbContext _db = new();
    private static readonly CurrentUser PM = new("pm-id", "pm", "PM", [Roles.PM]);

    [Fact]
    public async Task A_new_account_is_recorded_after_the_store_created_it_with_the_caller_as_actor()
    {
        var audit = TestAudit.Log(_db);

        var result = await new CreateUser(_identity, _permissions, audit, NullLogger<CreateUser>.Instance)
            .ExecuteAsync(new CreateUserRequest(" ana ", "Ana Lopez", "Passw0rd!", Roles.Member), PM);

        Assert.True(result.IsSuccess);
        var entry = Assert.Single(_db.Audit.Added);
        Assert.Equal(("user.created", "Created account ana (Member)"), (entry.Action, entry.Summary));
        Assert.Equal(("pm-id", "PM"), (entry.ActorId, entry.ActorName));
        Assert.Equal(1, _db.Saves);
        Assert.DoesNotContain("Passw0rd!", entry.Summary);
    }

    [Fact]
    public async Task A_refused_account_creation_records_nothing()
    {
        _identity.NextCreateFailures.Add(new IdentityFailure("PasswordTooShort", "Too short."));

        var result = await new CreateUser(_identity, _permissions, TestAudit.Log(_db), NullLogger<CreateUser>.Instance)
            .ExecuteAsync(new CreateUserRequest("ana", "Ana", "x", Roles.Lead), PM);

        Assert.Equal(ResultKind.Invalid, result.Kind);
        Assert.Empty(_db.Audit.Added);
        Assert.Equal(0, _db.Saves);
    }

    [Fact]
    public async Task An_edit_records_only_what_changed_and_an_edit_that_changes_nothing_records_nothing()
    {
        _identity.Users.Add((new UserAccount("lead-id", "sam", "Sam Lead", [Roles.Lead]), "x"));
        var update = TestUsers.Update(_identity, _permissions, TestAudit.Log(_db));

        await update.ExecuteAsync("lead-id", new UpdateUserRequest(" Sam Lead ", Roles.Lead, true), PM);
        Assert.Empty(_db.Audit.Added);

        await update.ExecuteAsync("lead-id", new UpdateUserRequest("Samuel", Roles.Member, true), PM);

        var entry = Assert.Single(_db.Audit.Added);
        Assert.Equal(("user.updated", "Edited account sam"), (entry.Action, entry.Summary));
        Assert.Equal(
            [("Full name", "Sam Lead", "Samuel"), ("Role", "Lead", "Member")],
            entry.Changes.Select(c => (c.Field, c.Before, c.After)));
    }

    [Fact]
    public async Task A_failing_audit_save_never_turns_a_successful_account_action_into_an_error()
    {
        _identity.Users.Add((new UserAccount("lead-id", "sam", "Sam Lead", [Roles.Lead]), "x"));
        _identity.Users.Add((new UserAccount("locked-id", "lou", "Lou", [Roles.Lead], IsLockedOut: true), "x"));
        var root = new CurrentUser("root-id", "root", "Root", [Roles.SuperAdmin]);
        var failing = new FailingAuditLog();

        var created = await new CreateUser(_identity, _permissions, failing, NullLogger<CreateUser>.Instance)
            .ExecuteAsync(new CreateUserRequest("ana", "Ana", "Passw0rd!", Roles.Lead), PM);
        var updated = await TestUsers.Update(_identity, _permissions, failing)
            .ExecuteAsync("lead-id", new UpdateUserRequest("Renamed", Roles.Lead, true), PM);
        var reset = await new ResetUserPassword(_identity, _permissions, failing, NullLogger<ResetUserPassword>.Instance)
            .ExecuteAsync("lead-id", new ResetUserPasswordRequest("Passw0rd!"), PM);
        var unlocked = await new UnlockUser(_identity, _permissions, failing, NullLogger<UnlockUser>.Instance).ExecuteAsync("locked-id", root);

        Assert.True(created.IsSuccess);
        Assert.True(updated.IsSuccess);
        Assert.True(reset.IsSuccess);
        Assert.True(unlocked.IsSuccess);
        Assert.Equal("Renamed", (await _identity.FindUserAsync("lead-id"))!.FullName);
    }

    [Fact]
    public async Task A_sign_in_is_recorded_whatever_the_outcome_and_a_failing_log_does_not_block_it()
    {
        _identity.Users.Add((new UserAccount("1", "lead", "Sam Lead", [Roles.Lead]), "Passw0rd!"));
        _identity.Users.Add((new UserAccount("2", "lou", "Lou", [Roles.Lead], IsLockedOut: true), "Passw0rd!"));
        var audit = TestAudit.Log(_db, ipAddress: "203.0.113.9");
        Login NewLogin(IAuditLog log) => new(_identity, new FakeTokenService(), _permissions, log, NullLogger<Login>.Instance);

        var good = await NewLogin(audit).ExecuteAsync(new LoginRequest("  lead ", "Passw0rd!"));
        var bad = await NewLogin(audit).ExecuteAsync(new LoginRequest("lead", "secret-guess"));
        var locked = await NewLogin(audit).ExecuteAsync(new LoginRequest("lou", "secret-guess"));
        var blank = await NewLogin(audit).ExecuteAsync(new LoginRequest("", "secret-guess"));
        var survived = await NewLogin(new FailingAuditLog()).ExecuteAsync(new LoginRequest("lead", "Passw0rd!"));

        Assert.True(good.IsSuccess);
        Assert.Equal(ResultKind.Unauthorized, bad.Kind);
        Assert.Equal(ResultKind.Forbidden, locked.Kind);
        Assert.Equal(ResultKind.Invalid, blank.Kind);
        Assert.True(survived.IsSuccess);
        Assert.Equal(["auth.login", "auth.login_failed", "auth.locked_out"], _db.Audit.Added.Select(e => e.Action));
        Assert.Equal(("1", "Sam Lead", "lead"), (_db.Audit.Added[0].ActorId, _db.Audit.Added[0].ActorName, _db.Audit.Added[0].Username));
        Assert.All(_db.Audit.Added.Skip(1), e => Assert.Null(e.ActorId));
        Assert.All(_db.Audit.Added, e => Assert.Equal("203.0.113.9", e.IpAddress));
        Assert.DoesNotContain(_db.Audit.Added, e => e.Summary.Contains("secret-guess") || e.Summary.Contains("Passw0rd!"));
    }
}
