using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Rbac;

public record CreateRoleRequest(string? Name);

/// <summary>
/// Creates a custom role with no modules. The name is checked against every existing role, ignoring case. Grants stored under
/// the name (left behind when a matrix save raced a delete) are removed in the same transaction, so a new role never
/// starts with modules nobody gave it.
/// </summary>
public sealed class CreateRole(IAppDbContext db, IIdentityService identity, IPermissionStore permissions, IAuditLog audit, ILogger<CreateRole> logger)
{
    public async Task<Result<RolesResponse>> ExecuteAsync(CreateRoleRequest request)
    {
        var errors = new ValidationErrors();
        var name = RoleNameRules.Validate(request.Name, "name", errors);
        if (name is null) return errors;

        var existing = await identity.ListRoleNamesAsync();
        if (existing.Any(r => string.Equals(r, name, StringComparison.OrdinalIgnoreCase)))
            return errors.Add("name", RoleMessages.NameTaken);

        try
        {
            await using var transaction = await db.BeginTransactionAsync();
            switch (await identity.CreateRoleAsync(name))
            {
                case RoleWrite.NameTaken:
                    return errors.Add("name", RoleMessages.NameTaken);
                case RoleWrite.Conflict:
                    return Result<RolesResponse>.Conflict(RoleMessages.Conflict); // leaving the transaction rolls it back
            }

            db.RolePermissions.RemoveRange(await db.RolePermissions.Where(r => r.RoleName == name).ToListAsync());
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception ex) when (DbErrors.IsLostRace(ex))
        {
            return Result<RolesResponse>.Conflict(RoleMessages.Conflict);
        }

        // The role exists in the identity store now (and the transaction above is closed); the entry is a separate save.
        await audit.TryRecordAndSaveAsync(logger, new AuditRecord(
            AuditAreas.Roles, "role.created", $"Created role {name}", "Role", name, name));

        await permissions.RefreshAfterWriteAsync(db, logger);
        return await GetRoleMatrix.LoadAsync(db, identity);
    }
}
