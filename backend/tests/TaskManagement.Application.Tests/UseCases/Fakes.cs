using TaskManagement.Application.Abstractions;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.MyCalendar;
using TaskManagement.Domain.Settings;
using TaskManagement.Domain.Teams;
using TaskManagement.Application.Calendar;
using TaskManagement.Application.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace TaskManagement.Application.Tests.UseCases;

/// <summary>An in-memory identity store: enough to exercise the use cases without ASP.NET Core Identity.</summary>
internal sealed class FakeIdentityService : IIdentityService
{
    public List<(UserAccount Account, string Password)> Users { get; } = [];
    public List<IdentityFailure> NextCreateFailures { get; } = [];
    public int CheckCalls { get; private set; }

    public Task<CredentialCheck> CheckCredentialsAsync(string username, string password)
    {
        CheckCalls++;
        var named = Users.FirstOrDefault(u => u.Account.Username == username);
        if (named.Account is { IsLockedOut: true }) return Task.FromResult(new CredentialCheck(null, true));
        var match = Users.FirstOrDefault(u => u.Account.Username == username && u.Password == password);
        return Task.FromResult(match.Account is null ? CredentialCheck.Failed : new CredentialCheck(match.Account));
    }

    public Task<IReadOnlyList<UserAccount>> ListUsersAsync() =>
        Task.FromResult<IReadOnlyList<UserAccount>>(Users.Select(u => u.Account).OrderBy(u => u.Username).ToList());

    public Task<CreateUserOutcome> CreateUserAsync(string username, string fullName, string password, string role)
    {
        if (NextCreateFailures.Count > 0)
            return Task.FromResult(new CreateUserOutcome(null, NextCreateFailures.ToList()));
        var account = new UserAccount(Guid.NewGuid().ToString(), username, fullName, [role]);
        Users.Add((account, password));
        return Task.FromResult(new CreateUserOutcome(account, []));
    }

    public List<IdentityFailure> NextResetFailures { get; } = [];
    public List<(string Id, string Password)> PasswordResets { get; } = [];

    public Task<UserAccount?> FindUserAsync(string id) =>
        Task.FromResult<UserAccount?>(Users.Select(u => u.Account).FirstOrDefault(a => a.Id == id));

    public Task<UserAccount?> UpdateUserAsync(string id, string fullName, string role, bool isActive)
    {
        var index = Users.FindIndex(u => u.Account.Id == id);
        if (index < 0) return Task.FromResult<UserAccount?>(null);
        var updated = Users[index].Account with { FullName = fullName, Roles = [role], IsActive = isActive };
        Users[index] = (updated, Users[index].Password);
        return Task.FromResult<UserAccount?>(updated);
    }

    public Task<IReadOnlyList<IdentityFailure>?> ResetPasswordAsync(string id, string newPassword)
    {
        if (!Users.Any(u => u.Account.Id == id)) return Task.FromResult<IReadOnlyList<IdentityFailure>?>(null);
        if (NextResetFailures.Count > 0) return Task.FromResult<IReadOnlyList<IdentityFailure>?>(NextResetFailures.ToList());
        PasswordResets.Add((id, newPassword));
        return Task.FromResult<IReadOnlyList<IdentityFailure>?>([]);
    }

    public Task<UserAccount?> UnlockUserAsync(string id)
    {
        var index = Users.FindIndex(u => u.Account.Id == id);
        if (index < 0) return Task.FromResult<UserAccount?>(null);
        var updated = Users[index].Account with { IsLockedOut = false };
        Users[index] = (updated, Users[index].Password);
        return Task.FromResult<UserAccount?>(updated);
    }

    public Task<bool> IsSessionCurrentAsync(string id, string securityStamp) =>
        Task.FromResult(Users.Any(u => u.Account.Id == id && u.Account.IsActive && u.Account.SecurityStamp == securityStamp));

    public Task<IReadOnlyDictionary<string, int>> CountUsersByRoleAsync() =>
        Task.FromResult<IReadOnlyDictionary<string, int>>(Users.SelectMany(u => u.Account.Roles).GroupBy(r => r).ToDictionary(g => g.Key, g => g.Count()));

    /// <summary>Every role name in the store; starts with the built-in four.</summary>
    public List<string> RoleNames { get; } = [.. Roles.BuiltIn];

    public Task<IReadOnlyList<string>> ListRoleNamesAsync() => Task.FromResult<IReadOnlyList<string>>(RoleNames.ToList());

    public Task<RoleWrite> CreateRoleAsync(string name)
    {
        if (RoleNames.Any(r => string.Equals(r, name, StringComparison.OrdinalIgnoreCase))) return Task.FromResult(RoleWrite.NameTaken);
        RoleNames.Add(name);
        return Task.FromResult(RoleWrite.Done);
    }

    /// <summary>When set, a delete changes nothing and reports this outcome (e.g. <see cref="RoleWrite.Conflict"/>, a lost race).</summary>
    public RoleWrite? ForceRoleWrite { get; set; }

    public Task<RoleWrite> DeleteRoleAsync(string name)
    {
        if (ForceRoleWrite is { } forced) return Task.FromResult(forced);
        var removed = RoleNames.RemoveAll(r => string.Equals(r, name, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(removed > 0 ? RoleWrite.Done : RoleWrite.NotFound);
    }
}

internal sealed class FakeTokenService : ITokenService
{
    public AccessToken Create(UserAccount user) => new("token-for-" + user.Username, DateTimeOffset.UnixEpoch);
}

/// <summary>Grants from a fixed table; SuperAdmin holds everything, as in the real store.</summary>
internal sealed class FakePermissionStore(Dictionary<string, string[]> grants) : IPermissionStore
{
    public bool Has(IEnumerable<string> roles, string permission) =>
        roles.Any(r => r == Roles.SuperAdmin || (grants.TryGetValue(r, out var held) && held.Contains(permission)));

    public string[] For(IEnumerable<string> roles)
    {
        var list = roles.ToList();
        return Permissions.All.Where(p => Has(list, p.Key)).Select(p => p.Key).ToArray();
    }

    public int Refreshes { get; private set; }

    public Task RefreshAfterWriteAsync(IAppDbContext db, ILogger logger)
    {
        Refreshes++;
        return Task.CompletedTask;
    }
}

/// <summary>
/// A database stand-in for use cases that only open a transaction and return before touching a table (a refused write): every
/// table throws, so a test also proves nothing was read or written.
/// </summary>
internal sealed class FakeAppDbContext : IAppDbContext
{
    public int TransactionsStarted { get; private set; }
    public int Commits { get; private set; }

    /// <summary>The only table that works: audit entries land here, and <see cref="Saves"/> counts the saves that followed.</summary>
    public FakeAuditSet Audit { get; } = new();
    public int Saves { get; private set; }

    /// <summary>When set, every save throws (a database that is down), leaving the Added entries as they were.</summary>
    public bool FailSaves { get; set; }

    public DbSet<Team> Teams => throw new NotSupportedException();
    public DbSet<TeamLead> TeamLeads => throw new NotSupportedException();
    public DbSet<TeamMember> TeamMembers => throw new NotSupportedException();
    public DbSet<Assignment> Assignments => throw new NotSupportedException();
    public DbSet<DayOff> DaysOff => throw new NotSupportedException();
    public DbSet<MoveNote> MoveNotes => throw new NotSupportedException();
    public DbSet<CalendarEntry> CalendarEntries => throw new NotSupportedException();
    public DbSet<CalendarEntrySkip> CalendarEntrySkips => throw new NotSupportedException();
    public DbSet<ReminderRead> ReminderReads => throw new NotSupportedException();
    public DbSet<Holiday> Holidays => throw new NotSupportedException();
    public DbSet<TaskManagement.Domain.Notifications.NotificationRead> NotificationReads => throw new NotSupportedException();
    public DbSet<SystemSetting> SystemSettings => throw new NotSupportedException();
    public DbSet<RolePermission> RolePermissions => throw new NotSupportedException();
    public DbSet<AuditEntry> AuditEntries => Audit;
    public ChangeTracker ChangeTracker => throw new NotSupportedException();
    public EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class => throw new NotSupportedException();
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Only a save that carries audit entries is allowed (RecordAndSaveAsync); any other save is still a test failure.
        if (Audit.Added.Count == 0) throw new NotSupportedException();
        if (FailSaves) throw new InvalidOperationException("database down");
        Saves++;
        return Task.FromResult(Audit.Added.Count);
    }
    public Task LockTeamAsync(Guid teamId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        TransactionsStarted++;
        return Task.FromResult<IDbContextTransaction>(new FakeTransaction(this));
    }

    private sealed class FakeTransaction(FakeAppDbContext pm) : IDbContextTransaction
    {
        public Guid TransactionId { get; } = Guid.NewGuid();
        public void Commit() => pm.Commits++;
        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            pm.Commits++;
            return Task.CompletedTask;
        }
        public void Rollback() { }
        public Task RollbackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>The default grants of the editable built-in roles, plus any extra roles a test needs.</summary>
internal static class TestGrants
{
    public static FakePermissionStore Defaults(Dictionary<string, string[]>? extra = null)
    {
        var grants = new Dictionary<string, string[]>
        {
            [Roles.PM] =
            [
                Permissions.CalendarView, Permissions.CalendarManage, Permissions.AllTeams, Permissions.Teams, Permissions.Holidays,
                Permissions.Users, Permissions.Audit,
            ],
            [Roles.Lead] = [Permissions.CalendarView, Permissions.CalendarManage],
            [Roles.Member] = [Permissions.CalendarView],
        };
        if (extra is not null)
            foreach (var (role, held) in extra) grants[role] = held;
        return new FakePermissionStore(grants);
    }
}

/// <summary>A list-backed audit table: <c>Add</c> records the entry; nothing else is supported.</summary>
internal sealed class FakeAuditSet : DbSet<AuditEntry>
{
    public List<AuditEntry> Added { get; } = [];

    public override IEntityType EntityType => throw new NotSupportedException();

    public override EntityEntry<AuditEntry> Add(AuditEntry entity)
    {
        Added.Add(entity);
        return null!;
    }

    public override EntityEntry<AuditEntry> Remove(AuditEntry entity)
    {
        Added.Remove(entity);
        return null!;
    }
}

/// <summary>A fixed caller (or none) for the audit log.</summary>
internal sealed class FakeCurrentActor(CurrentUser? current = null, string? ipAddress = null) : ICurrentActor
{
    public CurrentUser? Current { get; set; } = current;
    public string? IpAddress { get; set; } = ipAddress;
}

/// <summary>A clock that stands still, for time-stamped entries.</summary>
internal sealed class FakeClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

/// <summary>A real <see cref="TaskManagement.Application.Audit.AuditLog"/> over a fake context, for use cases that now take an <see cref="IAuditLog"/>.</summary>
internal static class TestAudit
{
    public static TaskManagement.Application.Audit.AuditLog Log(FakeAppDbContext? db = null, CurrentUser? actor = null, string? ipAddress = null) =>
        new(db ?? new FakeAppDbContext(), new FakeClock(DateTimeOffset.UnixEpoch), new FakeCurrentActor(actor, ipAddress));
}

/// <summary>An audit log whose save always fails, to prove that a failure never undoes the action that was already saved.</summary>
internal sealed class FailingAuditLog : IAuditLog
{
    public void Record(AuditRecord record, CurrentUser? actor = null) => throw new InvalidOperationException("audit down");

    public Task RecordAndSaveAsync(AuditRecord record, CurrentUser? actor = null, CancellationToken ct = default) =>
        throw new InvalidOperationException("audit down");
}

/// <summary>UpdateUser with a database that only opens transactions. Deactivating reads the calendar, so the API tests cover it.</summary>
internal static class TestUsers
{
    public static UpdateUser Update(IIdentityService identity, IPermissionStore permissions, IAuditLog audit)
    {
        var db = new FakeAppDbContext();
        return new UpdateUser(identity, permissions, db, new FutureAssignments(db, TimeProvider.System), audit, NullLogger<UpdateUser>.Instance);
    }
}
