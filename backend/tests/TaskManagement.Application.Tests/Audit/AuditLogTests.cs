using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Tests.UseCases;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Application.Tests.Audit;

public class AuditLogTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 3, 4, 5, TimeSpan.Zero);

    private readonly FakeAppDbContext _db = new();
    private readonly FakeCurrentActor _actor = new();

    private AuditLog Log() => new(_db, new FakeClock(Now), _actor);

    private AuditEntry Only() => Assert.Single(_db.Audit.Added);

    private static AuditRecord Rec(string area = AuditAreas.Calendar) => new(area, "stock.moved", "Received: +20 × Vitamin C");

    [Fact]
    public void Record_adds_one_entry_stamped_by_the_injected_clock()
    {
        _actor.Current = new CurrentUser("u1", "pm", "Olive PM", [Roles.PM]);

        Log().Record(new AuditRecord(AuditAreas.Calendar, "stock.moved", "Received: +20 × Vitamin C",
            "Product", "p1", "Vitamin C", [new AuditChange("Stock on hand", "5", "25")]));

        var entry = Only();
        Assert.Equal(Now, entry.At);
        Assert.Equal("u1", entry.ActorId);
        Assert.Equal("Olive PM", entry.ActorName);
        Assert.Equal("Calendar", entry.Area);
        Assert.Equal("stock.moved", entry.Action);
        Assert.Equal("Received: +20 × Vitamin C", entry.Summary);
        Assert.Equal(("Product", "p1", "Vitamin C"), (entry.TargetType, entry.TargetId, entry.TargetLabel));
        Assert.Equal([new AuditChange("Stock on hand", "5", "25")], entry.Changes);
        Assert.Equal(0, _db.Saves); // Record leaves the save to the caller's unit of work
    }

    [Fact]
    public void An_explicit_actor_overrides_the_current_one()
    {
        _actor.Current = new CurrentUser("u1", "pm", "Olive PM", []);

        Log().Record(Rec(), new CurrentUser("u2", "lead", "Sam Lead", []));

        Assert.Equal(("u2", "Sam Lead"), (Only().ActorId, Only().ActorName));
    }

    [Theory]
    [InlineData("Olive PM", "pm", "Olive PM")]
    [InlineData(null, "pm", "pm")]
    [InlineData("  ", "pm", "pm")]
    [InlineData(null, null, "Unknown")]
    [InlineData("", " ", "Unknown")]
    public void The_actor_name_falls_back_from_name_to_username_to_unknown(string? name, string? username, string expected)
    {
        _actor.Current = new CurrentUser("u1", username, name, []);

        Log().Record(Rec());

        Assert.Equal(expected, Only().ActorName);
    }

    [Fact]
    public void No_actor_leaves_the_id_and_name_null()
    {
        Log().Record(Rec());

        Assert.Null(Only().ActorId);
        Assert.Null(Only().ActorName);
    }

    [Fact]
    public void A_sign_in_entry_without_an_explicit_actor_ignores_the_current_caller()
    {
        _actor.Current = new CurrentUser("u1", "pm", "Olive PM", [Roles.PM]);

        Log().Record(Rec(AuditAreas.SignIn));
        Log().Record(Rec(AuditAreas.Calendar));

        Assert.Null(_db.Audit.Added[0].ActorId);
        Assert.Null(_db.Audit.Added[0].ActorName);
        Assert.Equal(("u1", "Olive PM"), (_db.Audit.Added[1].ActorId, _db.Audit.Added[1].ActorName));
    }

    [Fact]
    public void A_sign_in_entry_with_an_explicit_actor_uses_it()
    {
        _actor.Current = new CurrentUser("u1", "pm", "Olive PM", [Roles.PM]);

        Log().Record(Rec(AuditAreas.SignIn), new CurrentUser("u2", "lead", "Sam Lead", []));

        Assert.Equal(("u2", "Sam Lead"), (Only().ActorId, Only().ActorName));
    }

    [Fact]
    public void Over_long_text_is_cut_to_the_limits_never_thrown_on()
    {
        _actor.Current = new CurrentUser("u1", new string('u', 300), new string('n', 300), []);
        var big = new string('x', 900);

        Log().Record(new AuditRecord(new string('a', 90), new string('b', 90), big, new string('t', 90), new string('i', 90), new string('l', 300),
            [new AuditChange("Field", big, big)], new string('s', 300)));

        var entry = Only();
        Assert.Equal(200, entry.ActorName!.Length);
        Assert.Equal(30, entry.Area.Length);
        Assert.Equal(60, entry.Action.Length);
        Assert.Equal(500, entry.Summary.Length);
        Assert.Equal(40, entry.TargetType!.Length);
        Assert.Equal(64, entry.TargetId!.Length);
        Assert.Equal(200, entry.TargetLabel!.Length);
        Assert.Equal(100, entry.Username!.Length);
        Assert.Equal(500, entry.Changes[0].Before!.Length);
        Assert.Equal(500, entry.Changes[0].After!.Length);
    }

    [Fact]
    public void An_over_long_actor_name_built_from_the_username_is_cut_too()
    {
        _actor.Current = new CurrentUser("u1", new string('u', 300), null, []);

        Log().Record(Rec());

        Assert.Equal(200, Only().ActorName!.Length);
    }

    [Fact]
    public void The_ip_address_is_kept_for_sign_in_entries_only()
    {
        _actor.IpAddress = new string('9', 100);

        Log().Record(Rec(AuditAreas.SignIn));
        Log().Record(Rec(AuditAreas.Calendar));

        Assert.Equal(64, _db.Audit.Added[0].IpAddress!.Length);
        Assert.Null(_db.Audit.Added[1].IpAddress);
    }

    [Fact]
    public void Username_is_stored_as_given()
    {
        Log().Record(new AuditRecord(AuditAreas.SignIn, "auth.login_failed", "Failed sign-in for \"bob\"", Username: "bob"));

        Assert.Equal("bob", Only().Username);
    }

    [Fact]
    public async Task RecordAndSaveAsync_adds_the_entry_and_saves()
    {
        await Log().RecordAndSaveAsync(Rec());

        Assert.Single(_db.Audit.Added);
        Assert.Equal(1, _db.Saves);
    }
}

public class AuditLogSaveFailureTests
{
    [Fact]
    public async Task A_failed_save_stops_tracking_the_entry_and_still_throws()
    {
        var db = new FakeAppDbContext { FailSaves = true };
        var log = new AuditLog(db, new FakeClock(DateTimeOffset.UnixEpoch), new FakeCurrentActor());

        await Assert.ThrowsAsync<InvalidOperationException>(() => log.RecordAndSaveAsync(new AuditRecord(AuditAreas.Calendar, "stock.moved", "x")));

        Assert.Empty(db.Audit.Added);
    }
}

public class ChangeSetTests
{
    [Fact]
    public void Equal_pairs_are_skipped_and_Any_is_false_when_nothing_changed()
    {
        var changes = new ChangeSet().Add("Name", "A", "A").Add("Price", 1.5m, 1.5m).Add("Active", true, true).Add("Note", null, null);

        Assert.False(changes.Any);
        Assert.Empty(changes.ToList());
    }

    [Fact]
    public void Changed_pairs_are_formatted_with_the_invariant_culture()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        try
        {
            var changes = new ChangeSet()
                .Add("Price", 12.5m, 13.25m)
                .Add("Active", true, false)
                .Add("Remarks", null, "hello")
                .Add("Category", "Old", null)
                .Add("Name", "A", "A");

            Assert.True(changes.Any);
            Assert.Equal(
                [
                    new AuditChange("Price", "12.5", "13.25"),
                    new AuditChange("Active", "Yes", "No"),
                    new AuditChange("Remarks", null, "hello"),
                    new AuditChange("Category", "Old", null),
                ],
                changes.ToList());
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void A_pair_that_formats_the_same_is_skipped_even_when_the_types_differ()
    {
        Assert.False(new ChangeSet().Add("Quantity", 5, 5L).Any);
    }
}
