namespace TaskManagement.Application.Rbac;

/// <summary>The texts of the role refusals, in one place so the use cases and their tests agree.</summary>
public static class RoleMessages
{
    public const string NameTaken = "A role with this name already exists.";
    public const string BuiltInDelete = "Built-in roles cannot be deleted.";

    /// <summary>Another administrator changed the same roles at the same moment.</summary>
    public const string Conflict = UpdateRoleMatrix.ConflictMessage;

    public static string InUse(int accounts) =>
        accounts == 1
            ? "1 account still has this role. Move it first."
            : $"{accounts} accounts still have this role. Move them first.";
}
