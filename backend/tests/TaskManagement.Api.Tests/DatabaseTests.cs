using TaskManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManagement.Api.Tests;

public class DatabaseTests(EmptyDatabaseApiFactory factory) : IClassFixture<EmptyDatabaseApiFactory>
{
    [Fact]
    public async Task Database_is_created_and_fully_migrated_on_startup()
    {
        _ = factory.CreateClient(); // forces the host (and startup migration) to run

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.True(await db.Database.CanConnectAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }
}
