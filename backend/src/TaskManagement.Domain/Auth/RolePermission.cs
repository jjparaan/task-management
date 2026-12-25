namespace TaskManagement.Domain.Auth;

/// <summary>
/// One stored grant: <see cref="RoleName"/> may use the module <see cref="Permission"/>. SuperAdmin never has rows:
/// it is granted every permission in code, so a new permission reaches it automatically and it cannot be locked out.
/// </summary>
public class RolePermission
{
    public string RoleName { get; set; } = "";
    public string Permission { get; set; } = "";
}
