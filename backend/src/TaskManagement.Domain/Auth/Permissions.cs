namespace TaskManagement.Domain.Auth;

/// <param name="SuperAdminOnly">
/// Reserved for the SuperAdmin role: it cannot be granted to any other role, and a stored grant of it to another role is ignored.
/// </param>
/// <param name="PmOrAbove">
/// Reserved for the PM and SuperAdmin roles: it cannot be granted to Lead, Member or a custom role, and a stored grant of it to one of
/// those is ignored.
/// </param>
public sealed record PermissionDefinition(
    string Key, string Label, string Description, bool SuperAdminOnly = false, bool PmOrAbove = false);

/// <summary>
/// The permission registry. A permission grants a module's screens and its API. The order here is the order everywhere
/// (menus, the Roles screen, <c>permissions</c> in /api/auth/me).
/// </summary>
public static class Permissions
{
    public const string CalendarView = "calendar_view";
    public const string CalendarManage = "calendar_manage";
    public const string AllTeams = "all_teams";
    public const string Teams = "teams";
    public const string Holidays = "holidays";
    public const string Users = "users";
    public const string SystemConfig = "system_config";
    public const string Roles = "roles";
    public const string Audit = "audit";

    public static readonly IReadOnlyList<PermissionDefinition> All =
    [
        new(CalendarView, "Scheduler", "See the schedule of your own team and of teams you lead."),
        new(CalendarManage, "Manage Scheduler", "Assign people, auto-assign and record days off in teams you lead. Includes Scheduler."),
        new(AllTeams, "All teams", "Use the two Scheduler permissions on every team, not only your own."),
        new(Teams, "Teams", "Create teams and choose their leads and members."),
        new(Holidays, "Holidays", "The holiday list the Scheduler and My Calendar use."),
        new(Users, "Users", "Accounts, their roles and passwords.", PmOrAbove: true),
        new(SystemConfig, "System Config", "System settings, such as members per day.", SuperAdminOnly: true),
        new(Roles, "Roles", "Which modules each role can open.", SuperAdminOnly: true),
        new(Audit, "Audit log", "Who did what, and when."),
    ];

    public static bool IsKnown(string key) => All.Any(p => p.Key == key);

    /// <summary>True for a module only the SuperAdmin role may hold (System Config, Roles).</summary>
    public static bool IsSuperAdminOnly(string key) => All.Any(p => p.Key == key && p.SuperAdminOnly);

    /// <summary>
    /// Whether a stored grant of the module to the role counts. A SuperAdmin-only module is never granted to a stored role,
    /// and a PM-or-above module (Users) only to the PM role. SuperAdmin is not stored: it holds every module in code.
    /// </summary>
    public static bool IsGrantable(string key, string role) =>
        All.FirstOrDefault(p => p.Key == key) is { } p && !p.SuperAdminOnly && (!p.PmOrAbove || role == Auth.Roles.PM);
}
