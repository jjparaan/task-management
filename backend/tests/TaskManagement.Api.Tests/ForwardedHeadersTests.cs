using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace TaskManagement.Api.Tests;

public class ForwardedHeadersTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private WebApplicationFactory<Program> Host(bool forwardedHeaders) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:LoginPerMinute"] = "1",
                ["ForwardedHeaders:Enabled"] = forwardedHeaders ? "true" : "false",
            })));

    private static async Task<HttpStatusCode> LoginAsync(HttpClient client, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { username = "nobody", password = "wrong" }),
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        return (await client.SendAsync(request)).StatusCode;
    }

    [Fact]
    public async Task When_enabled_each_forwarded_client_ip_gets_its_own_rate_limit_bucket()
    {
        using var host = Host(forwardedHeaders: true);
        var client = host.CreateClient();

        var first = await LoginAsync(client, "203.0.113.10");
        var sameClientAgain = await LoginAsync(client, "203.0.113.10");
        var differentClient = await LoginAsync(client, "203.0.113.11");

        Assert.Equal(HttpStatusCode.Unauthorized, first);
        Assert.Equal(HttpStatusCode.TooManyRequests, sameClientAgain);
        Assert.Equal(HttpStatusCode.Unauthorized, differentClient);
    }

    [Fact]
    public async Task By_default_the_header_is_ignored_so_a_client_cannot_pick_its_own_bucket()
    {
        using var host = Host(forwardedHeaders: false);
        var client = host.CreateClient();

        var first = await LoginAsync(client, "203.0.113.20");
        var spoofed = await LoginAsync(client, "203.0.113.21");

        Assert.Equal(HttpStatusCode.Unauthorized, first);
        Assert.Equal(HttpStatusCode.TooManyRequests, spoofed);
    }
}
