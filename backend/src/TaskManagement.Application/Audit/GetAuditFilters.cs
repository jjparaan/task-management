using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Application.Audit;

/// <summary>An account in the log with the role(s) it holds now (the log does not keep the role an entry was made under).</summary>
public sealed record AuditActorDto(string Id, string Name, string[] Roles);

public sealed record AuditFiltersDto(List<AuditActorDto> Actors, List<string> Roles, List<string> Areas);

/// <summary>
/// What the Audit log page offers in its filters: every account that appears in the log (once each, under the name of its
/// latest entry, by name) with its current roles, the roles those accounts hold (so the page can narrow users by role and
/// roles by user), and the areas.
/// </summary>
public sealed class GetAuditFilters(IAppDbContext db, IIdentityService identity)
{
    public async Task<Result<AuditFiltersDto>> ExecuteAsync()
    {
        var actors = await db.AuditEntries.AsNoTracking()
            .Where(a => a.ActorId != null)
            .GroupBy(a => a.ActorId!)
            .Select(g => new
            {
                Id = g.Key,
                Name = g.OrderByDescending(a => a.At).ThenByDescending(a => a.Id).Select(a => a.ActorName).First(),
            })
            .ToListAsync();

        var rolesById = (await identity.ListUsersAsync()).ToDictionary(u => u.Id, u => u.Roles, StringComparer.Ordinal);
        var dtos = actors
            .Select(a => new AuditActorDto(a.Id, a.Name ?? "Unknown", rolesById.GetValueOrDefault(a.Id) ?? []))
            .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ThenBy(a => a.Id, StringComparer.Ordinal)
            .ToList();
        var roles = dtos.SelectMany(a => a.Roles).Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase).ToList();

        return new AuditFiltersDto(dtos, roles, [.. AuditAreas.All]);
    }
}
