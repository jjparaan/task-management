using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Auth;
using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Application.Rbac;

public record PermissionDto(string Key, string Label, string Description, bool SuperAdminOnly, bool PmOrAbove);

public record RoleDto(string Name, bool Locked, bool BuiltIn, string[] Permissions, int UserCount);

public record RolesResponse(PermissionDto[] Permissions, RoleDto[] Roles);

/// <summary>The permission registry and, for every role, the modules it holds and how many accounts have it.</summary>
public sealed class GetRoleMatrix(IAppDbContext db, IIdentityService identity)
{
    public async Task<Result<RolesResponse>> ExecuteAsync() => await LoadAsync(db, identity);

    internal static async Task<RolesResponse> LoadAsync(IAppDbContext db, IIdentityService identity)
    {
        var grants = (await db.RolePermissions.AsNoTracking().ToListAsync())
            .GroupBy(r => r.RoleName).ToDictionary(g => g.Key, g => g.Select(r => r.Permission).ToHashSet());
        var counts = await identity.CountUsersByRoleAsync();

        // Built-in roles first, in code order; custom roles after them, by name.
        var stored = await identity.ListRoleNamesAsync();
        var names = Roles.BuiltIn
            .Concat(stored.Where(n => !Roles.IsBuiltIn(n)).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
            .ToList();

        var roles = names.Select(name => new RoleDto(
            name,
            Locked: name == Roles.SuperAdmin,
            BuiltIn: Roles.IsBuiltIn(name),
            Permissions: Permissions.All
                // A stored grant a role cannot hold (stale or hand-inserted: SuperAdmin-only, or PM-or-above to a role other than PM) grants nothing, so it is not shown either.
                .Where(p => name == Roles.SuperAdmin || (Permissions.IsGrantable(p.Key, name) && grants.TryGetValue(name, out var set) && set.Contains(p.Key)))
                .Select(p => p.Key).ToArray(),
            UserCount: counts.TryGetValue(name, out var count) ? count : 0));

        return new RolesResponse(
            Permissions.All.Select(p => new PermissionDto(p.Key, p.Label, p.Description, p.SuperAdminOnly, p.PmOrAbove)).ToArray(),
            roles.ToArray());
    }
}
