using System.Net;
using TaskManagement.Application.Auth;
using TaskManagement.Domain.Auth;
using TaskManagement.Infrastructure.Caching;
using TaskManagement.Infrastructure.Identity;
using TaskManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Api.Tests;

/// <summary>
/// Which endpoint family each role reaches with the default grants. Read-only: it never changes a grant, so it always sees the defaults.
/// </summary>
public class RbacMatrixTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // One representative read route per module.
    private static readonly (string Permission, string Url, HttpStatusCode Allowed)[] Families =
    [
        (Permissions.CalendarView, "/api/calendar/teams", HttpStatusCode.OK),
        (Permissions.Teams, "/api/admin/teams", HttpStatusCode.OK),
        (Permissions.Holidays, "/api/admin/holidays", HttpStatusCode.OK),
        (Permissions.Holidays, "/api/admin/holidays/usual?year=2027", HttpStatusCode.OK),
        (Permissions.Users, "/api/admin/users", HttpStatusCode.OK),
        (Permissions.SystemConfig, "/api/admin/settings", HttpStatusCode.OK),
        (Permissions.Roles, "/api/admin/roles", HttpStatusCode.OK),
        (Permissions.Audit, "/api/admin/audit", HttpStatusCode.OK),
        (Permissions.Audit, "/api/admin/audit/filters", HttpStatusCode.OK),
    ];

    [Fact]
    public async Task Anonymous_callers_get_401_everywhere()
    {
        var client = factory.CreateClient();

        foreach (var (_, url, _) in Families)
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData(Roles.SuperAdmin, new[] { "calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "system_config", "roles", "audit" })]
    [InlineData(Roles.PM, new[] { "calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "audit" })]
    [InlineData(Roles.Lead, new[] { "calendar_view", "calendar_manage" })]
    [InlineData(Roles.Member, new[] { "calendar_view" })]
    public async Task Each_role_reaches_exactly_its_default_modules(string role, string[] granted)
    {
        var client = await factory.ClientAsync(role);

        foreach (var (permission, url, allowed) in Families)
        {
            var expected = granted.Contains(permission) ? allowed : HttpStatusCode.Forbidden;
            Assert.True(expected == (await client.GetAsync(url)).StatusCode, $"{role} {url} should be {expected}");
        }
    }

    [Fact]
    public async Task The_pm_is_forbidden_from_system_settings_and_roles_for_every_method()
    {
        var pmClient = await factory.ClientAsync(Roles.PM);

        Assert.Equal(HttpStatusCode.Forbidden, (await pmClient.GetAsync("/api/admin/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pmClient.PostJsonAsync("/api/admin/settings", new { name = "x", value = "1" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pmClient.PutJsonAsync("/api/admin/settings", new { items = Array.Empty<object>() })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pmClient.GetAsync("/api/admin/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pmClient.PutJsonAsync("/api/admin/roles", new { roles = Array.Empty<object>() })).StatusCode);
    }

    [Fact]
    public async Task The_health_check_is_open_to_everyone()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
    }

    // ---- /api/auth/me and login ----

    [Theory]
    [InlineData(Roles.SuperAdmin, new[] { "calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "system_config", "roles", "audit" })]
    [InlineData(Roles.PM, new[] { "calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "audit" })]
    [InlineData(Roles.Lead, new[] { "calendar_view", "calendar_manage" })]
    [InlineData(Roles.Member, new[] { "calendar_view" })]
    public async Task Me_returns_the_callers_permissions_in_registry_order(string role, string[] granted)
    {
        var client = await factory.ClientAsync(role);

        var me = await (await client.GetAsync("/api/auth/me")).ReadAsAsync<MeResponse>();

        Assert.Equal(granted, me.Permissions);
        Assert.Equal([role], me.Roles);
    }

    [Fact]
    public async Task Login_returns_the_same_permissions_as_me()
    {
        var response = await factory.CreateClient().PostJsonAsync("/api/auth/login",
            new { username = ApiFactory.PmUsername, password = ApiFactory.Password });

        var login = await response.ReadAsAsync<LoginResponse>();

        Assert.Equal(["calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "audit"], login.Permissions);
    }

    [Fact]
    public async Task A_user_with_several_roles_holds_the_union_of_their_permissions()
    {
        var deskRole = await factory.CreateCustomRoleAsync(null, "calendar_view", "teams");
        var username = await factory.CreateUserAsync(Roles.Lead);
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            await users.AddToRoleAsync((await users.FindByNameAsync(username))!, deskRole);
        }
        var client = factory.CreateClient();
        var login = await (await client.PostJsonAsync("/api/auth/login", new { username, password = ApiFactory.Password })).ReadAsAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", login.AccessToken);

        var me = await (await client.GetAsync("/api/auth/me")).ReadAsAsync<MeResponse>();

        Assert.Equal(["calendar_view", "calendar_manage", "teams"], me.Permissions);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/teams")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/users")).StatusCode);
    }

    // Every endpoint but sign-in and health, and the permission it requires ("a&b": it takes both; "signed in": none, it keeps to what is the caller's own). Adding an admin route without a row here, removing a row's
    // route, or changing (or dropping) a route's permission makes the test below fail.
    private static readonly string[] ExpectedAdminRoutes =
    [
        "GET /api/calendar/teams => calendar_view",
        "GET /api/calendar/{teamId:guid} => calendar_view",
        "PUT /api/calendar/{teamId:guid}/days/{date} => calendar_manage",
        "PUT /api/calendar/{teamId:guid}/days => calendar_manage",
        "POST /api/calendar/{teamId:guid}/days-off => calendar_manage",
        "POST /api/calendar/{teamId:guid}/days-off/remove => calendar_manage",
        "GET /api/calendar/{teamId:guid}/unexpected-leave => calendar_manage",
        "POST /api/calendar/{teamId:guid}/unexpected-leave => calendar_manage",
        "POST /api/calendar/{teamId:guid}/auto-assign/preview => calendar_manage",
        "POST /api/calendar/{teamId:guid}/auto-assign => calendar_manage",
        "POST /api/calendar/{teamId:guid}/clear => calendar_manage",
        "GET /api/my-calendar => signed in",
        "POST /api/my-calendar/entries => signed in",
        "PUT /api/my-calendar/entries/{id:guid} => signed in",
        "DELETE /api/my-calendar/entries/{id:guid} => signed in",
        "GET /api/notifications => signed in",
        "POST /api/notifications/read => signed in",
        "POST /api/notifications/reminders/read => signed in",
        "POST /api/notifications/read-all => signed in",
        "GET /api/admin/teams => teams",
        "POST /api/admin/teams => teams",
        "PUT /api/admin/teams/{id:guid} => teams",
        "POST /api/admin/teams/{id:guid}/archive => teams",
        "POST /api/admin/teams/{id:guid}/restore => teams",
        "GET /api/admin/holidays => holidays",
        "GET /api/admin/holidays/usual => holidays",
        "POST /api/admin/holidays => holidays",
        "POST /api/admin/holidays/bulk => holidays",
        "PUT /api/admin/holidays/{id:guid} => holidays",
        "DELETE /api/admin/holidays/{id:guid} => holidays",
        "GET /api/admin/users => users",
        "GET /api/admin/users/roles => users",
        "POST /api/admin/users => users",
        "PUT /api/admin/users/{id} => users",
        "POST /api/admin/users/{id}/password => users",
        "POST /api/admin/users/{id}/unlock => users",
        "GET /api/admin/settings => system_config",
        "POST /api/admin/settings => system_config",
        "PUT /api/admin/settings => system_config",
        "GET /api/admin/roles => roles",
        "PUT /api/admin/roles => roles",
        "POST /api/admin/roles => roles",
        "DELETE /api/admin/roles/{name} => roles",
        "GET /api/admin/audit => audit",
        "GET /api/admin/audit/filters => audit",
    ];

    [Fact]
    public async Task Every_admin_route_requires_exactly_the_permission_in_the_table()
    {
        _ = factory.Server;
        var endpoints = factory.Services.GetServices<Microsoft.AspNetCore.Routing.EndpointDataSource>()
            .SelectMany(s => s.Endpoints)
            .OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/admin", StringComparison.OrdinalIgnoreCase)
                || e.RoutePattern.RawText!.StartsWith("/api/calendar", StringComparison.OrdinalIgnoreCase)
                || e.RoutePattern.RawText!.StartsWith("/api/my-calendar", StringComparison.OrdinalIgnoreCase)
                || e.RoutePattern.RawText!.StartsWith("/api/notifications", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var actual = new List<string>();
        foreach (var endpoint in endpoints)
        {
            var pattern = endpoint.RoutePattern.RawText!.TrimEnd('/');
            var methods = endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods ?? [];
            var required = endpoint.Metadata.GetOrderedMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>();
            var policies = required.Select(a => a.Policy).Where(p => p is not null).ToList();
            Assert.Empty(endpoint.Metadata.GetOrderedMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>());
            Assert.NotEmpty(required);
            Assert.All(policies, p => Assert.StartsWith("permission:", p)); // no old role policy stacked on top
            var permission = policies.Count == 0 ? "signed in" : string.Join("&", policies.Select(p => p!["permission:".Length..]));
            foreach (var method in methods) actual.Add($"{method} {pattern} => {permission}");
        }

        Assert.Equal(ExpectedAdminRoutes.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }
}

/// <summary>The SuperAdmin account seed.</summary>
public class SuperAdminSeedTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("superadmin")]
    [InlineData("SUPERADMIN")]
    [InlineData("  SuperAdmin ")]
    public async Task The_seeded_superadmin_logs_in_whatever_the_username_case(string username)
    {
        var response = await factory.CreateClient().PostJsonAsync("/api/auth/login",
            new { username, password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.ReadAsAsync<LoginResponse>();
        Assert.Equal("superadmin", login.Username);
        Assert.Equal("Super Admin", login.FullName);
        Assert.Equal([Roles.SuperAdmin], login.Roles);
        Assert.Equal(["calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "system_config", "roles", "audit"], login.Permissions);
    }

    [Fact]
    public async Task Seeding_again_creates_no_second_account_and_keeps_the_existing_password()
    {
        _ = factory.Server;
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Seed:SuperAdminUsername"] = "SuperAdmin", // another casing of the existing name
            ["Seed:SuperAdminPassword"] = "Another-Passw0rd!",
        }).Build();

        using (var scope = factory.Services.CreateScope())
        {
            await IdentitySeeder.SeedAsync(scope.ServiceProvider, config);
            await IdentitySeeder.SeedAsync(scope.ServiceProvider, config);
        }

        var superAdmins = await factory.WithDbAsync(db => db.Users.CountAsync(u => u.NormalizedUserName == "SUPERADMIN"));
        Assert.Equal(1, superAdmins);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().PostJsonAsync("/api/auth/login",
            new { username = "superadmin", password = ApiFactory.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostJsonAsync("/api/auth/login",
            new { username = "superadmin", password = "Another-Passw0rd!" })).StatusCode);
    }

    [Fact]
    public async Task Nothing_is_created_when_the_seed_is_not_configured()
    {
        _ = factory.Server;
        var before = await factory.WithDbAsync(db => db.Users.CountAsync());
        var blank = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Seed:SuperAdminUsername"] = "",
            ["Seed:SuperAdminPassword"] = "",
        }).Build();

        using (var scope = factory.Services.CreateScope())
            await IdentitySeeder.SeedAsync(scope.ServiceProvider, blank);

        Assert.Equal(before, await factory.WithDbAsync(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task The_users_api_never_creates_pm_or_superadmin_accounts()
    {
        var pmClient = await factory.ClientAsync(Roles.PM);

        foreach (var role in new[] { Roles.PM, Roles.SuperAdmin })
        {
            var response = await pmClient.PostJsonAsync("/api/admin/users",
                new { username = $"x-{Guid.NewGuid():N}", fullName = "X", password = "Str0ng!pass", role });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }
}

/// <summary>The default grants written by the Initial migration, and the seeder leaving them alone.</summary>
public class RbacSeedingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly (string Role, string Permission)[] Defaults =
    [
        ("PM", "calendar_view"), ("PM", "calendar_manage"), ("PM", "all_teams"), ("PM", "teams"), ("PM", "holidays"), ("PM", "users"), ("PM", "audit"),
        ("Lead", "calendar_view"), ("Lead", "calendar_manage"),
        ("Member", "calendar_view"),
    ];

    private static async Task<List<(string Role, string Permission)>> GrantsAsync(AppDbContext db) =>
        (await db.RolePermissions.AsNoTracking().OrderBy(r => r.RoleName).ThenBy(r => r.Permission).ToListAsync())
            .Select(r => (r.RoleName, r.Permission)).ToList();

    [Fact]
    public async Task A_fresh_database_has_the_default_grants_and_the_pm_has_no_system_config()
    {
        var grants = await factory.WithDbAsync(GrantsAsync);

        Assert.Equal(Defaults.OrderBy(d => d.Role).ThenBy(d => d.Permission), grants);
        Assert.DoesNotContain(grants, g => g.Role == "PM" && g.Permission == "system_config");
        Assert.DoesNotContain(grants, g => g.Role == "SuperAdmin"); // computed in code, never stored
    }

    [Fact]
    public async Task The_seeder_does_not_re_add_a_grant_that_was_removed()
    {
        await factory.WithDbAsync(db => db.RolePermissions.Where(r => r.RoleName == "PM" && r.Permission == "holidays").ExecuteDeleteAsync());
        try
        {
            using (var scope = factory.Services.CreateScope())
            {
                await IdentitySeeder.SeedAsync(scope.ServiceProvider, factory.Services.GetRequiredService<IConfiguration>());
                await IdentitySeeder.SeedAsync(scope.ServiceProvider, factory.Services.GetRequiredService<IConfiguration>());
            }

            var grants = await factory.WithDbAsync(GrantsAsync);
            Assert.DoesNotContain(("PM", "holidays"), grants);
            Assert.Contains(("PM", "teams"), grants);
            // The reloaded cache agrees with the database.
            var pm = await factory.ClientAsync(Roles.PM);
            Assert.Equal(HttpStatusCode.Forbidden, (await pm.GetAsync("/api/admin/holidays")).StatusCode);
        }
        finally
        {
            await factory.WithDbAsync(async db =>
            {
                db.RolePermissions.Add(new RolePermission { RoleName = "PM", Permission = "holidays" });
                await db.SaveChangesAsync();
                await factory.Services.GetRequiredService<PermissionCache>().RefreshAsync(db);
            });
        }
    }

    [Fact]
    public void The_stored_defaults_only_use_registered_permissions()
    {
        Assert.All(Defaults, d => Assert.True(Permissions.IsKnown(d.Permission)));
        Assert.All(Defaults, d => Assert.Contains(d.Role, Roles.BuiltIn));
    }
}

/// <summary>Collects log messages so a test can assert that a problem was reported at ERROR level.</summary>
internal sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly List<(LogLevel Level, string Message)> _entries = [];

    public IReadOnlyList<(LogLevel Level, string Message)> Errors
    {
        get
        {
            lock (_entries) return _entries.Where(e => e.Level >= LogLevel.Error).ToList();
        }
    }

    public void Clear()
    {
        lock (_entries) _entries.Clear();
    }

    public ILogger CreateLogger(string categoryName) => new Capture(this);

    public void Dispose()
    {
    }

    private sealed class Capture(CapturingLoggerProvider pmClient) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (pmClient._entries) pmClient._entries.Add((logLevel, formatter(state, exception)));
        }
    }
}

/// <summary>A SuperAdmin seed that cannot do its job is reported loudly, never crashes startup and never promotes an existing account.</summary>
public class SuperAdminSeedSafetyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static IConfiguration Config(string? superAdminUsername) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Seed:SuperAdminUsername"] = superAdminUsername,
            ["Seed:SuperAdminPassword"] = ApiFactory.Password,
        }).Build();

    private (WebApplicationFactory<Program> Host, CapturingLoggerProvider Logs) NewHost()
    {
        var logs = new CapturingLoggerProvider();
        var host = factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddLogging(l => l.AddProvider(logs))));
        _ = host.Server;
        logs.Clear(); // what the host logged while starting is not under test
        return (host, logs);
    }

    private static async Task<bool> IsSuperAdminAsync(IServiceProvider services, string username)
    {
        var users = services.GetRequiredService<UserManager<AppUser>>();
        return await users.FindByNameAsync(username) is { } user && await users.IsInRoleAsync(user, Roles.SuperAdmin);
    }

    [Fact]
    public async Task A_superadmin_username_taken_by_a_non_superadmin_is_an_error_and_the_account_is_not_promoted()
    {
        var (host, logs) = NewHost();
        using var _ = host;
        var taken = await factory.CreateUserAsync(Roles.Lead);
        using var scope = host.Services.CreateScope();

        await IdentitySeeder.SeedAsync(scope.ServiceProvider, Config(taken)); // must not throw

        var error = Assert.Single(logs.Errors);
        Assert.Contains(taken, error.Message);
        Assert.Contains("not a SuperAdmin", error.Message);
        Assert.Contains("not promoted", error.Message);
        Assert.False(await IsSuperAdminAsync(scope.ServiceProvider, taken));
    }

    [Fact]
    public async Task A_healthy_seed_logs_no_error()
    {
        var (host, logs) = NewHost();
        using var _ = host;
        using var scope = host.Services.CreateScope();

        await IdentitySeeder.SeedAsync(scope.ServiceProvider, Config(ApiFactory.SuperAdminUsername));

        Assert.Empty(logs.Errors);
    }
}

/// <summary>Own database, because the test removes the only SuperAdmin from its role for a moment.</summary>
public class NoSuperAdminSeedTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Startup_logs_an_error_when_nobody_holds_the_superadmin_role_and_does_not_crash()
    {
        var logs = new CapturingLoggerProvider();
        using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddLogging(l => l.AddProvider(logs))));
        _ = host.Server;
        using var scope = host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var superAdmin = (await users.FindByNameAsync(ApiFactory.SuperAdminUsername))!;
        await users.RemoveFromRoleAsync(superAdmin, Roles.SuperAdmin);
        logs.Clear();
        try
        {
            var blank = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();

            await IdentitySeeder.SeedAsync(scope.ServiceProvider, blank); // must not throw

            var error = Assert.Single(logs.Errors);
            Assert.Contains("SuperAdmin", error.Message);
            Assert.Contains("System Config and Roles cannot be opened", error.Message);
        }
        finally
        {
            await users.AddToRoleAsync(superAdmin, Roles.SuperAdmin);
        }
    }
}
