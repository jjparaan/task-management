using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Application.Rbac;
using Microsoft.Extensions.Logging.Abstractions;

namespace TaskManagement.Application.Tests.UseCases;

/// <summary>A delete that lost a race to another administrator is a conflict to reload from, not a taken name or an error.</summary>
public class RoleWriteConflictTests
{
    private readonly FakeIdentityService _identity = new();
    private readonly FakeAppDbContext _db = new();
    private readonly FakePermissionStore _permissions = TestGrants.Defaults();

    public RoleWriteConflictTests()
    {
        _identity.RoleNames.Add("Cashier");
        _identity.ForceRoleWrite = RoleWrite.Conflict;
    }

    [Fact]
    public async Task Delete_returns_a_conflict_and_commits_nothing()
    {
        var result = await new DeleteRole(_db, _identity, _permissions, TestAudit.Log(_db), NullLogger<DeleteRole>.Instance).ExecuteAsync("Cashier");

        Assert.Equal(ResultKind.Conflict, result.Kind);
        Assert.Equal(RoleMessages.Conflict, result.Message);
        Assert.Equal("These roles were changed by someone else. Reload and try again.", result.Message);
        Assert.Contains("Cashier", _identity.RoleNames);
        Assert.Equal(0, _db.Commits);
        Assert.Equal(0, _permissions.Refreshes);
    }
}
