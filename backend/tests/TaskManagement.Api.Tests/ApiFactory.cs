using System.Net.Http.Headers;
using TaskManagement.Application.Auth;
using TaskManagement.Domain.Auth;
using TaskManagement.Infrastructure.Caching;
using TaskManagement.Infrastructure.Identity;
using TaskManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace TaskManagement.Api.Tests;

/// <summary>
/// TestServer leaves <c>RemoteIpAddress</c> null, so every request would share one rate-limit partition.
/// A request carrying <see cref="Header"/> gets that value as its client IP, letting tests exercise per-IP behaviour.
/// </summary>
public sealed class TestClientIpStartupFilter : IStartupFilter
{
    public const string Header = "X-Test-Client-Ip";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            if (context.Request.Headers.TryGetValue(Header, out var ip) && System.Net.IPAddress.TryParse(ip, out var address))
                context.Connection.RemoteIpAddress = address;
            return nextMiddleware();
        });
        next(app);
    };
}

/// <summary>
/// Boots the API against a brand-new PostgreSQL database that is dropped when the fixture is disposed.
/// One instance per test class (use <c>IClassFixture&lt;ApiFactory&gt;</c>).
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string PmUsername = "pm";
    /// <summary>One key for the whole run, so tests can sign or break tokens themselves.</summary>
    public static readonly string SigningKey = $"{Guid.NewGuid():N}{Guid.NewGuid():N}";

    public const string SuperAdminUsername = "superadmin";

    /// <summary>The password of every account a test run creates: made up for the run, never written down.</summary>
    public static readonly string Password = $"Aa1!{Guid.NewGuid():N}";

    private static readonly Lazy<string> ServerLogin = new(ServerConnectionString);

    private readonly string _databaseName = $"tm_test_{Guid.NewGuid():N}";

    private string TestConnectionString =>
        new NpgsqlConnectionStringBuilder(ServerLogin.Value) { Database = _databaseName }.ToString();

    /// <summary>
    /// The PostgreSQL server the tests use: <c>TM_TEST_PG</c>, or else the one in the API's user secrets. Only the server and
    /// the login are used; each test class gets a database of its own.
    /// </summary>
    private static string ServerConnectionString()
    {
        var configured = Environment.GetEnvironmentVariable("TM_TEST_PG");
        if (string.IsNullOrWhiteSpace(configured))
            configured = new ConfigurationBuilder().AddUserSecrets<Program>(optional: true).Build().GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(configured))
            throw new InvalidOperationException("No PostgreSQL server for the tests. Run scripts/set-local-secrets.ps1 first.");
        return new NpgsqlConnectionStringBuilder(configured) { Database = "postgres" }.ToString();
    }

    // Creating and dropping databases is heavy on the disk: several at once time out where one takes under a second.
    private static readonly SemaphoreSlim OneAtATime = new(1);

    // The migrated database every class starts from: copying it takes a second, running the migrations for each class took six.
    private static readonly string TemplateName = $"tm_test_{Guid.NewGuid():N}";

    private static readonly Lazy<Task> Template = new(async () =>
    {
        AppDomain.CurrentDomain.ProcessExit += (_, _) => RunOnServerAsync($"DROP DATABASE IF EXISTS \"{TemplateName}\" WITH (FORCE)").GetAwaiter().GetResult();
        await RunOnServerAsync($"CREATE DATABASE \"{TemplateName}\"");
        // Not pooled: a database with an open connection cannot be copied.
        var connection = new NpgsqlConnectionStringBuilder(ServerLogin.Value) { Database = TemplateName, Pooling = false }.ToString();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        await db.Database.MigrateAsync();
    });

    /// <summary>False for the test of the migration at startup itself, which needs an empty database.</summary>
    protected virtual bool StartsMigrated => true;

    private static async Task RunOnServerAsync(string sql)
    {
        await OneAtATime.WaitAsync();
        try
        {
            await using var connection = new NpgsqlConnection(ServerLogin.Value);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 120 };
            await command.ExecuteNonQueryAsync();
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    public async Task InitializeAsync()
    {
        if (StartsMigrated) await Template.Value;
        await RunOnServerAsync($"CREATE DATABASE \"{_databaseName}\"" + (StartsMigrated ? $" TEMPLATE \"{TemplateName}\"" : ""));
        await CreateUserAsync(Roles.PM, PmUsername);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = TestConnectionString,
                ["Database:MigrateOnStartup"] = "true",
                ["Jwt:Key"] = SigningKey,
                ["Jwt:Issuer"] = "task-management-tests",
                ["Jwt:Audience"] = "task-management-tests",
                ["Seed:SuperAdminUsername"] = SuperAdminUsername,
                ["Seed:SuperAdminPassword"] = Password,
                ["RateLimiting:LoginPerMinute"] = "1000",
                // Printing every request and SQL statement made the suite several times slower.
                ["Logging:LogLevel:Default"] = "Warning",
                ["Logging:LogLevel:Microsoft.AspNetCore"] = "Warning",
            });
        });
        builder.ConfigureServices(services =>
        {
            services.AddTransient<IStartupFilter, TestClientIpStartupFilter>();
            // Password hashing is slow on purpose; the tests sign in hundreds of times and do not test its strength.
            services.Configure<PasswordHasherOptions>(options => options.IterationCount = 1_000);
        });
    }

    /// <summary>Runs <paramref name="action"/> with a scoped <see cref="AppDbContext"/> (for arranging test data).</summary>
    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        _ = Server; // ensure the host has started
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public Task WithDbAsync(Func<AppDbContext, Task> action) =>
        WithDbAsync<int>(async db =>
        {
            await action(db);
            return 0;
        });

    /// <summary>Creates a user with the given role directly in the database and returns its username.</summary>
    public async Task<string> CreateUserAsync(string role, string? username = null)
    {
        _ = Server;
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        username ??= $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}";
        var user = new AppUser { UserName = username, FullName = $"Test {role}" };
        var created = await users.CreateAsync(user, Password);
        if (!created.Succeeded)
            throw new InvalidOperationException(string.Join("; ", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, role);
        return username;
    }

    /// <summary>The id behind a username.</summary>
    public Task<string> UserIdAsync(string username) =>
        WithDbAsync(db => db.Users.Where(u => u.UserName == username).Select(u => u.Id).SingleAsync());

    /// <summary>Creates an account and returns its id and display name (each name is different, so a list can be searched).</summary>
    public async Task<(string Id, string Name)> CreatePersonAsync(string role = Roles.Member, string? name = null)
    {
        var username = await CreateUserAsync(role);
        name ??= $"Person {Guid.NewGuid().ToString("N")[..8]}";
        await WithDbAsync(db => db.Users.Where(u => u.UserName == username).ExecuteUpdateAsync(u => u.SetProperty(x => x.FullName, name)));
        return (await UserIdAsync(username), name);
    }

    /// <summary>
    /// Arranges a custom role directly in the database, with the given grants, and refreshes the permission cache.
    /// Returns its name (a unique one unless <paramref name="name"/> is given).
    /// </summary>
    public async Task<string> CreateCustomRoleAsync(string? name = null, params string[] permissions)
    {
        _ = Server;
        name ??= "Role" + Guid.NewGuid().ToString("N")[..8];
        using var scope = Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var created = await roles.CreateAsync(new IdentityRole(name));
        if (!created.Succeeded)
            throw new InvalidOperationException(string.Join("; ", created.Errors.Select(e => e.Description)));

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var permission in permissions)
            db.RolePermissions.Add(new RolePermission { RoleName = name, Permission = permission });
        await db.SaveChangesAsync();
        await Services.GetRequiredService<PermissionCache>().RefreshAsync(db);
        return name;
    }

    /// <summary>
    /// Returns a client. With no role it is anonymous; otherwise it is logged in (via the real login endpoint)
    /// as the shared PM or the seeded SuperAdmin, or as a freshly created account on that role.
    /// </summary>
    public async Task<HttpClient> ClientAsync(string? role = null)
    {
        if (role is null) return CreateClient();

        var username = role switch
        {
            Roles.PM => PmUsername,
            Roles.SuperAdmin => SuperAdminUsername,
            _ => await CreateUserAsync(role),
        };
        return await SignInAsync(username);
    }

    /// <summary>A new account on that role, signed in.</summary>
    public async Task<(HttpClient Client, string Id)> SignedInPersonAsync(string role = Roles.Member)
    {
        var username = await CreateUserAsync(role);
        return (await SignInAsync(username), await UserIdAsync(username));
    }

    private async Task<HttpClient> SignInAsync(string username)
    {
        var client = CreateClient();
        var response = await client.PostJsonAsync("/api/auth/login", new { username, password = Password });
        response.EnsureSuccessStatusCode();
        var login = await response.ReadAsAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await using (var mine = new NpgsqlConnection(TestConnectionString)) NpgsqlConnection.ClearPool(mine);
        await RunOnServerAsync($"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)");
    }
}

/// <summary>Starts on an empty database, as a new installation does.</summary>
public sealed class EmptyDatabaseApiFactory : ApiFactory
{
    protected override bool StartsMigrated => false;
}
