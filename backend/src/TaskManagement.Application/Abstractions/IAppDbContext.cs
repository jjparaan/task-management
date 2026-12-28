using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.MyCalendar;
using TaskManagement.Domain.Notifications;
using TaskManagement.Domain.Settings;
using TaskManagement.Domain.Teams;

namespace TaskManagement.Application.Abstractions;

/// <summary>
/// The unit of work the use cases read and write through. Implemented by the EF Core context in Infrastructure; the
/// Identity tables are deliberately not exposed (use <see cref="IIdentityService"/>).
/// </summary>
public interface IAppDbContext
{
    DbSet<Team> Teams { get; }
    DbSet<TeamLead> TeamLeads { get; }
    DbSet<TeamMember> TeamMembers { get; }
    DbSet<Assignment> Assignments { get; }
    DbSet<DayOff> DaysOff { get; }
    DbSet<MoveNote> MoveNotes { get; }
    DbSet<Holiday> Holidays { get; }
    DbSet<CalendarEntry> CalendarEntries { get; }
    DbSet<CalendarEntrySkip> CalendarEntrySkips { get; }
    DbSet<ReminderRead> ReminderReads { get; }
    DbSet<NotificationRead> NotificationReads { get; }
    DbSet<SystemSetting> SystemSettings { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<AuditEntry> AuditEntries { get; }

    ChangeTracker ChangeTracker { get; }

    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Starts a database transaction; disposing it without committing rolls back.</summary>
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Inside a transaction, takes a row lock on the team (held until commit or rollback). Every write to a team's calendar or
    /// membership takes it first, so they run one after another; several teams are locked in ascending id order.
    /// </summary>
    Task LockTeamAsync(Guid teamId, CancellationToken cancellationToken = default);
}
