namespace TaskManagement.Domain.Auth;

public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string PM = "PM";
    public const string Lead = "Lead";
    public const string Member = "Member";

    /// <summary>
    /// The four roles the system itself relies on, in the order the Roles screen lists them. They cannot be deleted.
    /// Every other role in the identity store is a custom role.
    /// </summary>
    public static readonly string[] BuiltIn = [SuperAdmin, PM, Lead, Member];

    /// <summary>True for the name of a built-in role (ignoring case).</summary>
    public static bool IsBuiltIn(string name) => BuiltIn.Contains(name, StringComparer.OrdinalIgnoreCase);
}
