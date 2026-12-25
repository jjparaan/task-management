using TaskManagement.Api.Common;
using TaskManagement.Application.Audit;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Endpoints;

/// <summary>The audit log is read-only: there is deliberately no write route here.</summary>
public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAudit(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin/audit").RequirePermission(Permissions.Audit);
        admin.MapGet("/", List);
        admin.MapGet("/filters", Filters);
        return app;
    }

    private static async Task<IResult> List(
        ListAuditEntries listAuditEntries, string? from, string? to, string? actorId, string? role, string? area, string? search, int page = 1, int? pageSize = null,
        string? sort = null, string? dir = null) =>
        (await listAuditEntries.ExecuteAsync(new AuditQuery(from, to, actorId, role, area, search, page, pageSize, sort, dir))).ToOk();

    private static async Task<IResult> Filters(GetAuditFilters getAuditFilters) =>
        (await getAuditFilters.ExecuteAsync()).ToOk();
}
