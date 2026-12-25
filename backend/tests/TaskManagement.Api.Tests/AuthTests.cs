using System.Net;
using TaskManagement.Application.Auth;
using TaskManagement.Domain.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace TaskManagement.Api.Tests;

public class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Login_with_valid_credentials_returns_token_and_roles()
    {
        var client = factory.CreateClient();

        var response = await client.PostJsonAsync("/api/auth/login",
            new { username = ApiFactory.PmUsername, password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadAsAsync<LoginResponse>();
        Assert.False(string.IsNullOrWhiteSpace(body.AccessToken));
        Assert.Contains(Roles.PM, body.Roles);
        Assert.True(body.ExpiresAt > DateTimeOffset.UtcNow);
    }

    [Theory]
    [InlineData("PM")]
    [InlineData("pm")]
    [InlineData("  Pm  ")]
    public async Task Login_username_is_not_case_sensitive(string username)
    {
        var response = await factory.CreateClient().PostJsonAsync("/api/auth/login",
            new { username, password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadAsAsync<LoginResponse>();
        Assert.Equal(ApiFactory.PmUsername, body.Username);
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401()
    {
        var client = factory.CreateClient();

        var response = await client.PostJsonAsync("/api/auth/login",
            new { username = ApiFactory.PmUsername, password = "definitely-wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_with_unknown_username_returns_401()
    {
        var client = factory.CreateClient();

        var response = await client.PostJsonAsync("/api/auth/login",
            new { username = "nobody", password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_with_missing_fields_returns_400_validation_problem()
    {
        var client = factory.CreateClient();

        var response = await client.PostJsonAsync("/api/auth/login", new { username = "", password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_missing_username_reports_a_username_error()
    {
        var response = await factory.CreateClient().PostJsonAsync("/api/auth/login", new { username = " ", password = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.GetProperty("errors").TryGetProperty("username", out _));
    }

    [Fact]
    public async Task Account_is_locked_after_three_failed_attempts()
    {
        var username = await factory.CreateUserAsync(Roles.Lead);
        var client = factory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
            statuses.Add((await client.PostJsonAsync("/api/auth/login", new { username, password = "wrong-password" })).StatusCode);

        var response = await client.PostJsonAsync("/api/auth/login", new { username, password = ApiFactory.Password });

        // The third wrong password is the one that locks the account, and the person is told so from then on.
        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden], statuses);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Your account is locked after 3 failed sign-in attempts. Please contact an administrator to unlock it.",
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_locked_account_can_sign_in_again_once_unlocked_and_an_unknown_name_is_never_reported_locked()
    {
        var username = await factory.CreateUserAsync(Roles.Lead);
        var client = factory.CreateClient();
        for (var i = 0; i < 3; i++)
            await client.PostJsonAsync("/api/auth/login", new { username, password = "wrong-password" });

        var root = await factory.ClientAsync(Roles.SuperAdmin);
        var id = (await (await root.GetAsync("/api/admin/users")).ReadAsAsync<List<TaskManagement.Application.Users.UserDto>>()).Single(u => u.Username == username).Id;
        await root.PostAsync($"/api/admin/users/{id}/unlock", null);

        var again = await client.PostJsonAsync("/api/auth/login", new { username, password = ApiFactory.Password });
        var ghost = await client.PostJsonAsync("/api/auth/login", new { username = "ghost", password = "wrong-password" });

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, ghost.StatusCode);
    }

    [Fact]
    public async Task Me_without_token_returns_401()
    {
        var response = await factory.CreateClient().GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_with_token_returns_profile_and_roles()
    {
        var client = await factory.ClientAsync(Roles.Lead);

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.ReadAsAsync<MeResponse>();
        Assert.StartsWith("lead-", me.Username);
        Assert.Equal(new[] { Roles.Lead }, me.Roles);
    }

    [Fact]
    public async Task Me_returns_username_and_no_email()
    {
        var client = await factory.ClientAsync(Roles.PM);

        var json = await (await client.GetAsync("/api/auth/me")).Content.ReadAsStringAsync();

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(ApiFactory.PmUsername, doc.RootElement.GetProperty("username").GetString());
        Assert.False(doc.RootElement.TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Login_response_has_username_and_no_email()
    {
        var response = await factory.CreateClient().PostJsonAsync("/api/auth/login",
            new { username = ApiFactory.PmUsername, password = ApiFactory.Password });

        using var doc = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(ApiFactory.PmUsername, doc.RootElement.GetProperty("username").GetString());
        Assert.False(doc.RootElement.TryGetProperty("email", out _));
    }

    // ---- throttling ----

    private static HttpClient ClientFrom(WebApplicationFactory<Program> host, string ip)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.Header, ip);
        return client;
    }

    [Fact]
    public async Task Login_is_rate_limited_per_client_ip()
    {
        using var limited = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["RateLimiting:LoginPerMinute"] = "3" })));
        var attacker = ClientFrom(limited, "10.2.0.1");
        var bystander = ClientFrom(limited, "10.2.0.2");
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
            statuses.Add((await attacker.PostJsonAsync("/api/auth/login", new { username = "nobody", password = "wrong" })).StatusCode);

        // Even the right password is refused while the window is exhausted...
        var correct = await attacker.PostJsonAsync("/api/auth/login", new { username = ApiFactory.PmUsername, password = ApiFactory.Password });
        // ...but another client is unaffected.
        var other = await bystander.PostJsonAsync("/api/auth/login", new { username = ApiFactory.PmUsername, password = ApiFactory.Password });

        Assert.Equal(
            new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests },
            statuses);
        Assert.Equal(HttpStatusCode.TooManyRequests, correct.StatusCode);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_for_a_known_user_and_unknown_user_give_identical_bodies_and_title()
    {
        var client = factory.CreateClient();

        var unknown = await client.PostJsonAsync("/api/auth/login", new { username = "ghost", password = "wrong-password" });
        var wrong = await client.PostJsonAsync("/api/auth/login", new { username = ApiFactory.PmUsername, password = "wrong-password" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        var unknownBody = await unknown.Content.ReadAsStringAsync();
        Assert.Contains("Invalid username or password.", unknownBody);
        Assert.Equal(WithoutTraceId(unknownBody), WithoutTraceId(await wrong.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Unknown_and_known_usernames_get_identical_failure_responses()
    {
        var client = factory.CreateClient();

        var unknown = await client.PostJsonAsync("/api/auth/login", new { username = "nobody", password = "wrong-password" });
        var known = await client.PostJsonAsync("/api/auth/login", new { username = await factory.CreateUserAsync(Roles.Lead), password = "wrong-password" });

        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(known.StatusCode, unknown.StatusCode);
        Assert.Equal(WithoutTraceId(await known.Content.ReadAsStringAsync()), WithoutTraceId(await unknown.Content.ReadAsStringAsync()));
    }

    private static string WithoutTraceId(string json) => System.Text.RegularExpressions.Regex.Replace(json, "\"traceId\":\"[^\"]*\"", "");
}
