using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.Teams;
using TaskManagement.Infrastructure.Persistence;

namespace TaskManagement.Api.Tests;

/// <summary>Rules the database itself keeps, whatever the code above it does.</summary>
public class ModelTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly DateOnly Day = new(2027, 1, 4);

    private async Task<Guid> TeamAsync()
    {
        var name = $"Team {Guid.NewGuid():N}";
        var team = new Team { Name = name, NormalizedName = Team.Normalize(name), CreatedAt = DateTimeOffset.UtcNow };
        await AddAsync(team);
        return team.Id;
    }

    private Task AddAsync(object entity) => factory.WithDbAsync(async db =>
    {
        db.Add(entity);
        await db.SaveChangesAsync();
    });

    [Fact]
    public async Task Nobody_is_booked_twice_on_a_day_even_in_two_teams()
    {
        var (person, _) = await factory.CreatePersonAsync();
        var (one, two) = (await TeamAsync(), await TeamAsync());
        await AddAsync(new Assignment { TeamId = one, UserId = person, Date = Day, CreatedAt = DateTimeOffset.UtcNow });

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            AddAsync(new Assignment { TeamId = two, UserId = person, Date = Day, CreatedAt = DateTimeOffset.UtcNow }));
    }

    [Fact]
    public async Task A_person_is_in_one_team_only()
    {
        var (person, _) = await factory.CreatePersonAsync();
        await AddAsync(new TeamMember { TeamId = await TeamAsync(), UserId = person, JoinedOn = Day });
        var second = await TeamAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(new TeamMember { TeamId = second, UserId = person, JoinedOn = Day }));
    }

    [Fact]
    public async Task A_date_has_one_holiday()
    {
        await AddAsync(new Holiday { Date = Day, Name = "One" });

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(new Holiday { Date = Day, Name = "Two" }));
    }

    [Fact]
    public async Task Two_changes_to_one_team_wait_for_each_other_and_other_teams_do_not_wait()
    {
        var (team, other) = (await TeamAsync(), await TeamAsync());
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();
        using var third = factory.Services.CreateScope();
        var (a, b, c) = (Db(first), Db(second), Db(third));
        var holding = await a.BeginTransactionAsync();
        await a.LockTeamAsync(team);

        await using var waiting = await b.BeginTransactionAsync();
        var blocked = b.LockTeamAsync(team);
        await using var free = await c.BeginTransactionAsync();
        await c.LockTeamAsync(other).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.NotSame(blocked, await Task.WhenAny(blocked, Task.Delay(500)));

        await holding.CommitAsync();
        await blocked.WaitAsync(TimeSpan.FromSeconds(10));

        static AppDbContext Db(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<AppDbContext>();
    }
}
