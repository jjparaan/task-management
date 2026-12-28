using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManagement.Api.Tests;

/// <summary>
/// Every write endpoint (anything that is not a GET) is listed here, so adding one forces a human to edit this list
/// and so to see the audit rule: a write use case must take IAuditLog (guarded by the Architecture tests'
/// AuditGuardTests) and record an entry. Same method and route strings as the RBAC matrix.
/// </summary>
public class AuditWriteRouteGuardTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly string[] ExpectedWriteRoutes =
    [
        // Audited by their use cases.
        "POST /api/auth/login", // Login records sign-in success and failure
        "PUT /api/calendar/{teamId:guid}/days/{date}",
        "PUT /api/calendar/{teamId:guid}/days",
        "POST /api/calendar/{teamId:guid}/days-off",
        "POST /api/calendar/{teamId:guid}/days-off/remove",
        "POST /api/calendar/{teamId:guid}/unexpected-leave",
        "POST /api/calendar/{teamId:guid}/auto-assign",
        "POST /api/calendar/{teamId:guid}/clear",
        "POST /api/admin/teams",
        "PUT /api/admin/teams/{id:guid}",
        "POST /api/admin/teams/{id:guid}/archive",
        "POST /api/admin/teams/{id:guid}/restore",
        "POST /api/admin/holidays",
        "POST /api/admin/holidays/bulk",
        "PUT /api/admin/holidays/{id:guid}",
        "DELETE /api/admin/holidays/{id:guid}",
        "POST /api/admin/users",
        "PUT /api/admin/users/{id}",
        "POST /api/admin/users/{id}/password",
        "POST /api/admin/users/{id}/unlock",
        "POST /api/admin/settings",
        "PUT /api/admin/settings",
        "PUT /api/admin/roles",
        "POST /api/admin/roles",
        "DELETE /api/admin/roles/{name}",

        // Not audited: works out a plan and stores nothing.
        "POST /api/calendar/{teamId:guid}/auto-assign/preview",

        // Not audited: a person's own read marks.
        "POST /api/notifications/read",
        "POST /api/notifications/read-all",
        "POST /api/notifications/reminders/read",

        // Not audited: a person's own calendar is private.
        "POST /api/my-calendar/entries",
        "PUT /api/my-calendar/entries/{id:guid}",
        "DELETE /api/my-calendar/entries/{id:guid}",
    ];

    [Fact]
    public void Every_write_route_is_in_the_expected_list_and_the_list_has_no_stale_route()
    {
        _ = factory.Server;
        var actual = factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(s => s.Endpoints)
            .OfType<RouteEndpoint>()
            .SelectMany(endpoint =>
            {
                var pattern = endpoint.RoutePattern.RawText!.TrimEnd('/');
                // An endpoint that accepts any method (no method metadata) can write too: it shows up as "ANY" and must be listed.
                IReadOnlyList<string> methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["ANY"];
                return methods.Where(m => !string.Equals(m, "GET", StringComparison.OrdinalIgnoreCase)).Select(m => $"{m} {pattern}");
            })
            .ToList();

        var added = actual.Except(ExpectedWriteRoutes).Order(StringComparer.Ordinal).ToList();
        var stale = ExpectedWriteRoutes.Except(actual).Order(StringComparer.Ordinal).ToList();

        Assert.True(added.Count == 0 && stale.Count == 0,
            (added.Count == 0 ? "" : $"New write route(s): {string.Join(", ", added)}. Add to ExpectedWriteRoutes and make sure the use case records an audit entry. ")
            + (stale.Count == 0 ? "" : $"Stale route(s): {string.Join(", ", stale)}. Remove from ExpectedWriteRoutes."));
        Assert.Equal(ExpectedWriteRoutes.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }
}
