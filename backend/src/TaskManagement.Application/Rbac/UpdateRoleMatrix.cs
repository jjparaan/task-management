using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Rbac;

public record UpdateRoleItem(string? Name, List<string?>? Permissions);

public record UpdateRolesRequest(List<UpdateRoleItem?>? Roles);

/// <summary>
/// Replaces the modules of one or more roles: all of them are saved, or none. SuperAdmin cannot be changed, no other
/// role may hold a SuperAdmin-only module, and only PM may hold the Users module. Roles are created and deleted by CreateRole and DeleteRole.
/// </summary>
public sealed class UpdateRoleMatrix(
    IAppDbContext db, IIdentityService identity, IPermissionStore permissionStore, IAuditLog audit, ILogger<UpdateRoleMatrix> logger)
{
    public const string ReservedMessage = "Only SuperAdmin can hold the 'roles' and 'system_config' modules.";
    public const string PmReservedMessage = "Only PM and SuperAdmin can hold the 'users' module.";
    public const string ConflictMessage = "These roles were changed by someone else. Reload and try again.";

    public async Task<Result<RolesResponse>> ExecuteAsync(UpdateRolesRequest request)
    {
        var errors = new ValidationErrors();
        var items = request.Roles;
        if (items is null || items.Count == 0)
            return errors.Add("roles", "Provide at least one role to update.");

        // Validate every item first so one bad entry saves nothing. Errors are keyed by the index in the request array.
        var stored = await identity.ListRoleNamesAsync();
        var wanted = new Dictionary<string, HashSet<string>>();
        for (var index = 0; index < items.Count; index++)
        {
            var key = $"roles[{index}]";
            var item = items[index];
            var name = item?.Name?.Trim() ?? "";
            if (name.Length == 0)
            {
                errors.Add($"{key}.name", "Role name is required.");
                continue;
            }
            var role = stored.FirstOrDefault(r => string.Equals(r, name, StringComparison.OrdinalIgnoreCase));
            if (role is null)
            {
                errors.Add($"{key}.name", "Role not found.");
                continue;
            }
            if (role == Roles.SuperAdmin)
            {
                errors.Add($"{key}.name", "SuperAdmin always has full access and cannot be changed.");
                continue;
            }
            if (wanted.ContainsKey(role))
            {
                errors.Add($"{key}.name", "This role appears more than once.");
                continue;
            }

            var permissions = ValidatePermissions(errors, $"{key}.permissions", role, item!.Permissions);
            if (permissions is not null) wanted[role] = permissions;
        }
        if (errors.Any) return errors;

        var names = wanted.Keys.ToList();
        var existing = await db.RolePermissions.Where(r => names.Contains(r.RoleName)).ToListAsync();
        db.RolePermissions.RemoveRange(existing.Where(r => !wanted[r.RoleName].Contains(r.Permission)));
        foreach (var (role, permissions) in wanted)
            foreach (var permission in permissions.Where(p => !existing.Any(r => r.RoleName == role && r.Permission == p)))
                db.RolePermissions.Add(new RolePermission { RoleName = role, Permission = permission });

        // One entry per role whose set really changed, added before the one save so the change and its entries commit together.
        foreach (var (role, permissions) in wanted)
        {
            // Only the grants that counted before (a stored grant the role may not hold is ignored everywhere).
            var before = existing.Where(r => r.RoleName == role && Permissions.IsGrantable(r.Permission, role))
                .Select(r => r.Permission).ToHashSet();
            var changes = AccessChanges(before, permissions);
            if (changes.Count == 0) continue;
            audit.Record(new AuditRecord(
                AuditAreas.Roles, "role.access_changed", $"Changed access for {role}", "Role", role, role, changes));
        }

        if (db.ChangeTracker.HasChanges())
        {
            try
            {
                await db.SaveChangesAsync();
            }
            catch (Exception ex) when (DbErrors.IsLostRace(ex))
            {
                // Another administrator saved the same role at the same moment; nothing from this request was stored.
                return Result<RolesResponse>.Conflict(ConflictMessage);
            }
            await permissionStore.RefreshAfterWriteAsync(db, logger);
        }

        return await GetRoleMatrix.LoadAsync(db, identity);
    }

    /// <summary>One change per permission whose grant differs, in the registry's order, labelled as the Roles page shows it.</summary>
    private static IReadOnlyList<AuditChange> AccessChanges(HashSet<string> before, HashSet<string> after)
    {
        var changes = new ChangeSet();
        foreach (var permission in Permissions.All)
            changes.Add(permission.Label, Access(before.Contains(permission.Key)), Access(after.Contains(permission.Key)));
        return changes.ToList();
    }

    private static string Access(bool allowed) => allowed ? "Allowed" : "Not allowed";

    /// <summary>Checks every key against the registry (the list may be empty: the role then has no access) and de-duplicates. Null on error.</summary>
    private static HashSet<string>? ValidatePermissions(ValidationErrors errors, string field, string role, List<string?>? raw)
    {
        if (raw is null)
        {
            errors.Add(field, "Permissions are required (send an empty list for no access).");
            return null;
        }

        var result = new HashSet<string>();
        var valid = true;
        var reported = new HashSet<string>();
        foreach (var entry in raw)
        {
            var text = entry?.Trim() ?? "";
            var known = Permissions.All.FirstOrDefault(p => string.Equals(p.Key, text, StringComparison.OrdinalIgnoreCase));
            if (known is null)
            {
                errors.Add(field, $"Unknown permission '{text}'.");
                valid = false;
            }
            else if (!Permissions.IsGrantable(known.Key, role))
            {
                // One message of each kind per role, however many reserved modules were ticked.
                var message = known.SuperAdminOnly ? ReservedMessage : PmReservedMessage;
                if (reported.Add(message)) errors.Add(field, message);
                valid = false;
            }
            else result.Add(known.Key);
        }
        // Someone who manages a calendar must be able to open it.
        if (result.Contains(Permissions.CalendarManage)) result.Add(Permissions.CalendarView);
        return valid ? result : null;
    }
}
