using System.Text.Json;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using TaskManagement.Application.Abstractions;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Auth;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.MyCalendar;
using TaskManagement.Domain.Notifications;
using TaskManagement.Domain.Settings;
using TaskManagement.Domain.Teams;
using TaskManagement.Infrastructure.Identity;

namespace TaskManagement.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options), IAppDbContext
{
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamLead> TeamLeads => Set<TeamLead>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<DayOff> DaysOff => Set<DayOff>();
    public DbSet<MoveNote> MoveNotes => Set<MoveNote>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<CalendarEntry> CalendarEntries => Set<CalendarEntry>();
    public DbSet<CalendarEntrySkip> CalendarEntrySkips => Set<CalendarEntrySkip>();
    public DbSet<ReminderRead> ReminderReads => Set<ReminderRead>();
    public DbSet<NotificationRead> NotificationReads => Set<NotificationRead>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    private static readonly JsonSerializerOptions ChangesJson = new(JsonSerializerDefaults.Web);

    /// <summary>The EF context behind a port (there is no other implementation of <see cref="IAppDbContext"/>).</summary>
    public static AppDbContext From(IAppDbContext db) =>
        db as AppDbContext ?? throw new ArgumentException($"Expected an {nameof(AppDbContext)}.", nameof(db));

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        Database.BeginTransactionAsync(cancellationToken);

    // A PostgreSQL row lock, held until the surrounding transaction ends. FOR NO KEY UPDATE (not FOR UPDATE) still excludes other
    // lockers of the row, but does not conflict with the lock a foreign-key check takes when another insert references the team.
    public Task LockTeamAsync(Guid teamId, CancellationToken cancellationToken = default) =>
        Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Teams\" WHERE \"Id\" = {teamId} FOR NO KEY UPDATE", cancellationToken);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<AppUser>().Property(u => u.FullName).HasMaxLength(200);

        builder.Entity<Team>(e =>
        {
            e.Property(t => t.Name).HasMaxLength(60).IsRequired();
            e.Property(t => t.NormalizedName).HasMaxLength(60).IsRequired();
            e.HasIndex(t => t.NormalizedName).IsUnique();
        });

        // Accounts and teams are never deleted, so nothing cascades, except read marks and private entries, worth nothing without their owner.
        builder.Entity<TeamLead>(e =>
        {
            e.HasKey(l => new { l.TeamId, l.UserId });
            e.HasIndex(l => l.UserId);
            e.HasOne<Team>().WithMany().HasForeignKey(l => l.TeamId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TeamMember>(e =>
        {
            e.HasKey(m => m.UserId); // one team at a time
            e.HasIndex(m => m.TeamId);
            e.HasOne<Team>().WithMany().HasForeignKey(m => m.TeamId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Assignment>(e =>
        {
            e.Property(a => a.Source).HasConversion<string>().HasMaxLength(10);
            e.Property(a => a.CreatedBy).HasMaxLength(200).IsRequired();
            e.HasIndex(a => new { a.UserId, a.Date }).IsUnique(); // nobody is booked twice on a day
            e.HasIndex(a => new { a.TeamId, a.Date });
            e.HasOne<Team>().WithMany().HasForeignKey(a => a.TeamId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DayOff>(e =>
        {
            e.HasKey(d => new { d.UserId, d.Date });
            e.Property(d => d.Kind).HasConversion<string>().HasMaxLength(20);
            e.Property(d => d.CreatedBy).HasMaxLength(200).IsRequired();
            e.HasOne<AppUser>().WithMany().HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MoveNote>(e =>
        {
            e.Property(n => n.Reason).HasMaxLength(MoveNote.MaxReason);
            e.Property(n => n.CreatedBy).HasMaxLength(200).IsRequired();
            e.HasIndex(n => new { n.TeamId, n.From });
            e.HasOne<Team>().WithMany().HasForeignKey(n => n.TeamId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(n => n.SwapUserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Holiday>(e =>
        {
            e.Property(h => h.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(h => h.Date).IsUnique();
        });

        builder.Entity<CalendarEntry>(e =>
        {
            e.Property(c => c.Kind).HasConversion<string>().HasMaxLength(10);
            e.Property(c => c.Repeat).HasConversion<string>().HasMaxLength(10);
            e.Property(c => c.Title).HasMaxLength(CalendarEntry.MaxTitle).IsRequired();
            e.Property(c => c.Details).HasMaxLength(CalendarEntry.MaxDetails);
            e.HasIndex(c => new { c.UserId, c.Date });
            e.HasOne<AppUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CalendarEntrySkip>(e =>
        {
            e.HasKey(s => new { s.EntryId, s.Date });
            e.HasOne<CalendarEntry>().WithMany().HasForeignKey(s => s.EntryId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ReminderRead>(e =>
        {
            e.HasKey(r => new { r.EntryId, r.Date });
            e.HasOne<CalendarEntry>().WithMany().HasForeignKey(r => r.EntryId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<NotificationRead>(e =>
        {
            e.HasKey(r => new { r.UserId, r.TeamId, r.Month });
            e.HasOne<AppUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Team>().WithMany().HasForeignKey(r => r.TeamId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SystemSetting>(e =>
        {
            e.Property(s => s.Name).HasMaxLength(100).IsRequired();
            e.Property(s => s.NormalizedName).HasMaxLength(100).IsRequired();
            e.Property(s => s.Value).HasMaxLength(500).IsRequired();
            e.Property(s => s.Remarks).HasMaxLength(500);
            e.HasIndex(s => s.NormalizedName).IsUnique();
        });

        builder.Entity<RolePermission>(e =>
        {
            e.HasKey(r => new { r.RoleName, r.Permission });
            e.Property(r => r.RoleName).HasMaxLength(256).IsRequired();
            e.Property(r => r.Permission).HasMaxLength(100).IsRequired();
        });

        builder.Entity<AuditEntry>(e =>
        {
            e.Property(a => a.ActorId).HasMaxLength(450);
            e.Property(a => a.ActorName).HasMaxLength(200);
            e.Property(a => a.Area).HasMaxLength(30).IsRequired();
            e.Property(a => a.Action).HasMaxLength(60).IsRequired();
            e.Property(a => a.Summary).HasMaxLength(500).IsRequired();
            e.Property(a => a.TargetType).HasMaxLength(40);
            e.Property(a => a.TargetId).HasMaxLength(64);
            e.Property(a => a.TargetLabel).HasMaxLength(200);
            e.Property(a => a.Username).HasMaxLength(100);
            e.Property(a => a.IpAddress).HasMaxLength(64);
            // The list of changes is stored as one jsonb document (the Application project may not reference EF Core Relational).
            e.Property(a => a.Changes)
                .HasColumnType("jsonb")
                .HasDefaultValueSql("'[]'::jsonb")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, ChangesJson),
                    s => JsonSerializer.Deserialize<List<AuditChange>>(s, ChangesJson) ?? new List<AuditChange>(),
                    new ValueComparer<List<AuditChange>>(
                        (a, b) => a!.SequenceEqual(b!),
                        v => v.Aggregate(0, (hash, c) => HashCode.Combine(hash, c)),
                        v => v.ToList()));
            e.HasIndex(a => a.At).IsDescending();
            e.HasIndex(a => new { a.Area, a.At }).IsDescending(false, true);
            e.HasIndex(a => new { a.ActorId, a.At }).IsDescending(false, true);
        });
    }
}
