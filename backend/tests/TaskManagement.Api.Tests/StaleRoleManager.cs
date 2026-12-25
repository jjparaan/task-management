using TaskManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Api.Tests;

/// <summary>
/// A role manager that loses every race: right after it hands out a role it changes the stored concurrency stamp from another
/// connection, as a second administrator saving in between would, so the caller's next write is refused as stale.
/// </summary>
internal sealed class StaleRoleManager(
    IServiceProvider services,
    IRoleStore<IdentityRole> store,
    IEnumerable<IRoleValidator<IdentityRole>> validators,
    ILookupNormalizer normalizer,
    IdentityErrorDescriber errors,
    ILogger<RoleManager<IdentityRole>> logger) : RoleManager<IdentityRole>(store, validators, normalizer, errors, logger)
{
    public override async Task<IdentityRole?> FindByNameAsync(string roleName)
    {
        var role = await base.FindByNameAsync(roleName);
        if (role is not null)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var id = role.Id;
            await db.Roles.Where(r => r.Id == id).ExecuteUpdateAsync(s => s.SetProperty(r => r.ConcurrencyStamp, Guid.NewGuid().ToString()));
        }
        return role;
    }

    /// <summary>A host on the same database whose role manager always reads a role that is stale by the time it is written.</summary>
    public static WebApplicationFactory<Program> Host(ApiFactory factory) =>
        factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddScoped<RoleManager<IdentityRole>, StaleRoleManager>()));
}
