using TaskManagement.Application.Auth;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Auth;
using TaskManagement.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManagement.Api.Tests;

public class AuditPersistenceTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task An_entry_with_changes_round_trips_through_jsonb()
    {
        var entry = new AuditEntry
        {
            At = new DateTimeOffset(DateTimeOffset.UtcNow.Ticks / 10 * 10, TimeSpan.Zero), // PostgreSQL keeps microseconds
            ActorId = "u1",
            ActorName = "Olive PM",
            Area = AuditAreas.Teams,
            Action = "product.updated",
            Summary = "Edited product Vitamin C",
            TargetType = "Product",
            TargetId = "p1",
            TargetLabel = "Vitamin C",
            Changes = [new AuditChange("Price", "10.00", "12.50"), new AuditChange("Remarks", null, "say \"hi\" ₱")],
        };
        await factory.WithDbAsync(async db =>
        {
            db.AuditEntries.Add(entry);
            await db.SaveChangesAsync();
        });

        var loaded = await factory.WithDbAsync(db => db.AuditEntries.AsNoTracking().SingleAsync(a => a.Id == entry.Id));

        Assert.Equal(entry.At, loaded.At);
        Assert.Equal(entry.Changes, loaded.Changes);
        Assert.Equal(("u1", "Olive PM", "Teams", "product.updated"), (loaded.ActorId, loaded.ActorName, loaded.Area, loaded.Action));
        Assert.Null(loaded.Username);
        Assert.Null(loaded.IpAddress);
    }

    [Fact]
    public async Task An_entry_with_no_changes_stores_an_empty_list()
    {
        var entry = new AuditEntry { At = DateTimeOffset.UtcNow, Area = AuditAreas.SignIn, Action = "auth.login", Summary = "Signed in" };
        await factory.WithDbAsync(async db =>
        {
            db.AuditEntries.Add(entry);
            await db.SaveChangesAsync();
        });

        var (loaded, json) = await factory.WithDbAsync(async db => (
            await db.AuditEntries.AsNoTracking().SingleAsync(a => a.Id == entry.Id),
            await db.Database.SqlQuery<string>($"""SELECT "Changes"::text AS "Value" FROM "AuditEntries" WHERE "Id" = {entry.Id}""").SingleAsync()));

        Assert.Empty(loaded.Changes);
        Assert.Equal("[]", json);
    }

    [Fact]
    public async Task Entries_list_newest_first_by_time()
    {
        var marker = $"order-{Guid.NewGuid():N}";
        var now = DateTimeOffset.UtcNow;
        await factory.WithDbAsync(async db =>
        {
            foreach (var minutes in new[] { -30, -10, -20 })
                db.AuditEntries.Add(new AuditEntry { At = now.AddMinutes(minutes), Area = AuditAreas.Calendar, Action = "sale.recorded", Summary = marker + minutes });
            await db.SaveChangesAsync();
        });

        var summaries = await factory.WithDbAsync(db => db.AuditEntries.Where(a => a.Summary.StartsWith(marker))
            .OrderByDescending(a => a.At).Select(a => a.Summary).ToListAsync());

        Assert.Equal([marker + "-10", marker + "-20", marker + "-30"], summaries);
    }

    [Fact]
    public async Task A_pm_holds_audit_by_default_and_a_lead_and_a_member_do_not()
    {
        async Task<string[]> PermissionsOf(string role)
        {
            var client = await factory.ClientAsync(role);
            var me = await (await client.GetAsync("/api/auth/me")).ReadAsAsync<MeResponse>();
            return me.Permissions.ToArray();
        }

        Assert.Contains("audit", await PermissionsOf(Roles.PM));
        Assert.Contains("audit", await PermissionsOf(Roles.SuperAdmin));
        Assert.DoesNotContain("audit", await PermissionsOf(Roles.Lead));
        Assert.DoesNotContain("audit", await PermissionsOf(Roles.Member));
        Assert.Equal(1, await factory.WithDbAsync(db => db.RolePermissions.CountAsync(r => r.Permission == "audit")));
    }

    [Fact]
    public async Task The_registered_audit_log_saves_an_entry_without_a_signed_in_caller()
    {
        var marker = $"di-{Guid.NewGuid():N}";
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IAuditLog>()
                .RecordAndSaveAsync(new AuditRecord(AuditAreas.Settings, "setting.updated", marker, Changes: [new AuditChange("Value", "1", "2")]));

        var saved = await factory.WithDbAsync(db => db.AuditEntries.AsNoTracking().SingleAsync(a => a.Summary == marker));

        Assert.Null(saved.ActorId);
        Assert.Null(saved.ActorName);
        Assert.Null(saved.IpAddress);
        Assert.True(saved.At > DateTimeOffset.UtcNow.AddMinutes(-1) && saved.At <= DateTimeOffset.UtcNow);
        Assert.Equal([new AuditChange("Value", "1", "2")], saved.Changes);
    }

    [Fact]
    public async Task The_time_indexes_are_newest_first()
    {
        var defs = await factory.WithDbAsync(db => db.Database.SqlQuery<string>(
            $"""SELECT indexdef AS "Value" FROM pg_indexes WHERE tablename = 'AuditEntries' AND indexname <> 'PK_AuditEntries'""").ToListAsync());

        Assert.Contains(defs, d => d.Contains("(\"At\" DESC)"));
        Assert.Contains(defs, d => d.Contains("(\"Area\", \"At\" DESC)"));
        Assert.Contains(defs, d => d.Contains("(\"ActorId\", \"At\" DESC)"));
        Assert.Equal(3, defs.Count);
    }
}
