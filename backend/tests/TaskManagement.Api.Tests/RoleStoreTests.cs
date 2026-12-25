using TaskManagement.Application.Abstractions;
using TaskManagement.Domain.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManagement.Api.Tests;

/// <summary>The role operations of the identity store, against the real database.</summary>
public class RoleStoreTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string NewName() => "Role" + Guid.NewGuid().ToString("N")[..8];

    private async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider);
    }

    private Task<T> WithIdentityAsync<T>(Func<IIdentityService, Task<T>> action) =>
        WithScopeAsync(services => action(services.GetRequiredService<IIdentityService>()));

    [Fact]
    public async Task Create_adds_a_role_and_refuses_a_name_taken_ignoring_case()
    {
        var name = NewName();

        Assert.Equal(RoleWrite.Done, await WithIdentityAsync(i => i.CreateRoleAsync(name)));
        Assert.Equal(RoleWrite.NameTaken, await WithIdentityAsync(i => i.CreateRoleAsync(name.ToUpperInvariant())));
        Assert.Contains(name, await WithIdentityAsync(i => i.ListRoleNamesAsync()));
    }

    [Fact]
    public async Task The_list_holds_the_built_in_roles()
    {
        var names = await WithIdentityAsync(i => i.ListRoleNamesAsync());

        Assert.All(Roles.BuiltIn, role => Assert.Contains(role, names));
    }

    [Fact]
    public async Task Delete_removes_the_role_and_reports_an_unknown_one()
    {
        var name = NewName();
        await WithIdentityAsync(i => i.CreateRoleAsync(name));

        Assert.Equal(RoleWrite.Done, await WithIdentityAsync(i => i.DeleteRoleAsync(name)));
        Assert.DoesNotContain(name, await WithIdentityAsync(i => i.ListRoleNamesAsync()));
        Assert.Equal(RoleWrite.NotFound, await WithIdentityAsync(i => i.DeleteRoleAsync(name)));
    }

    [Fact]
    public async Task A_delete_that_loses_a_race_reports_a_conflict_not_an_error()
    {
        var name = NewName();
        await WithIdentityAsync(i => i.CreateRoleAsync(name));
        using var stale = StaleRoleManager.Host(factory);
        using var scope = stale.Services.CreateScope();
        var identity = scope.ServiceProvider.GetRequiredService<IIdentityService>();

        Assert.Equal(RoleWrite.Conflict, await identity.DeleteRoleAsync(name));
        Assert.Contains(name, await WithIdentityAsync(i => i.ListRoleNamesAsync())); // the delete did not go through
    }
}
