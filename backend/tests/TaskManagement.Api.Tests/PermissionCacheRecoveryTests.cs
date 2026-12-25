using System.Net;
using System.Net.Http.Headers;
using TaskManagement.Application.Auth;
using TaskManagement.Domain.Auth;
using TaskManagement.Infrastructure.Caching;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManagement.Api.Tests;

/// <summary>
/// A committed revocation must never stay ineffective: the post-write refresh retries, and a background refresher
/// reloads the snapshot on a timer (here every second) and survives failures.
/// </summary>
public class PermissionCacheRecoveryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private (WebApplicationFactory<Program> Host, FlakyPermissionCache Cache) NewHost()
    {
        var cache = new FlakyPermissionCache();
        var host = factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?> { ["Rbac:RefreshSeconds"] = "1" }));
            b.ConfigureServices(s => s.AddSingleton<PermissionCache>(cache));
        });
        return (host, cache);
    }

    /// <summary>A custom role with two modules. Make it before the host, whose own cache loads at startup.</summary>
    private Task<string> NewRoleAsync() => factory.CreateCustomRoleAsync(null, "teams", "holidays");

    private async Task<HttpClient> PersonOnAsync(WebApplicationFactory<Program> host, string role)
    {
        var username = await factory.CreateUserAsync(role);
        var client = host.CreateClient();
        var login = await (await client.PostJsonAsync("/api/auth/login", new { username, password = ApiFactory.Password })).ReadAsAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    [Fact]
    public async Task The_refresh_after_a_write_is_retried_so_a_brief_failure_does_not_leave_the_revocation_ineffective()
    {
        var role = await NewRoleAsync();
        var (host, cache) = NewHost();
        using var _ = host;
        var superAdmin = await SystemSettingsTests.SuperAdminOnAsync(host);
        var lead = await PersonOnAsync(host, role);
        try
        {
            cache.FailNext(2); // the first two attempts fail, the third succeeds

            var response = await RolesApi.PutAsync(superAdmin, RolesApi.Item(role, "holidays"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await lead.GetAsync("/api/admin/teams")).StatusCode); // already in force
        }
        finally
        {
            cache.FailNext(0);
        }
    }

    [Fact]
    public async Task A_revocation_whose_refresh_keeps_failing_takes_effect_through_the_background_refresher()
    {
        var role = await NewRoleAsync();
        var (host, cache) = NewHost();
        using var _ = host;
        var superAdmin = await SystemSettingsTests.SuperAdminOnAsync(host);
        var lead = await PersonOnAsync(host, role);
        Assert.Equal(HttpStatusCode.OK, (await lead.GetAsync("/api/admin/teams")).StatusCode);
        try
        {
            cache.FailRefresh = true; // the write commits, every post-write attempt fails
            // A background tick that started before this point could still publish after the write; let it finish first.
            await Task.Delay(TimeSpan.FromMilliseconds(1500));

            var response = await RolesApi.PutAsync(superAdmin, RolesApi.Item(role, "holidays"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            // The old snapshot stays in force while refreshes fail, across several background ticks (which must not crash the loop)...
            await Task.Delay(TimeSpan.FromMilliseconds(2500));
            Assert.Equal(HttpStatusCode.OK, (await lead.GetAsync("/api/admin/teams")).StatusCode);

            // ...and the first tick after the database becomes reachable again applies the revocation.
            cache.FailRefresh = false;
            Assert.Equal(HttpStatusCode.Forbidden, await WaitForStatusAsync(lead, "/api/admin/teams", HttpStatusCode.Forbidden, TimeSpan.FromSeconds(8)));
        }
        finally
        {
            cache.FailRefresh = false;
        }
    }

    [Fact]
    public async Task A_change_written_behind_the_apis_back_is_picked_up_within_the_interval()
    {
        // Models another API instance (or a manual fix) changing a grant: this process's cache never saw the write.
        var role = await NewRoleAsync();
        var (host, _) = NewHost();
        using var _ = host;
        var lead = await PersonOnAsync(host, role);
        Assert.Equal(HttpStatusCode.OK, (await lead.GetAsync("/api/admin/teams")).StatusCode);
        await factory.WithDbAsync(db =>
            db.RolePermissions.Where(r => r.RoleName == role && r.Permission == Permissions.Teams).ExecuteDeleteAsync());
        Assert.Equal(HttpStatusCode.Forbidden, await WaitForStatusAsync(lead, "/api/admin/teams", HttpStatusCode.Forbidden, TimeSpan.FromSeconds(8)));
    }

    private static async Task<HttpStatusCode> WaitForStatusAsync(HttpClient client, string url, HttpStatusCode wanted, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            var status = (await client.GetAsync(url)).StatusCode;
            if (status == wanted || DateTime.UtcNow > deadline) return status;
            await Task.Delay(200);
        }
    }
}
