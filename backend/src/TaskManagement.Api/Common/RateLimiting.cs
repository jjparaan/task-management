using System.Threading.RateLimiting;
using TaskManagement.Application.Abstractions;
using TaskManagement.Domain.Settings;

namespace TaskManagement.Api.Common;

public static class RateLimiting
{
    /// <summary>Fixed one-minute windows per client IP for the login endpoint; a rejected request gets 429.</summary>
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(RateLimitPolicies.Login, context => PerClientFixedWindow(
                context,
                context.RequestServices.GetRequiredService<IConfiguration>().GetValue("RateLimiting:LoginPerMinute", 10)));
        });

    // The limit is read per request, but a client's limiter is created on its first request and keeps that limit until it
    // goes idle, so a changed limit applies to new clients and after a quiet minute.
    private static RateLimitPartition<string> PerClientFixedWindow(HttpContext context, int limit)
    {
        var permitLimit = Math.Max(1, limit);
        return RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = TimeSpan.FromMinutes(1) });
    }
}
