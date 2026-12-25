using TaskManagement.Application.Common;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Application.Rbac;

/// <summary>What a custom role's name may be. Uniqueness against the custom roles is checked by the use case that knows them.</summary>
public static class RoleNameRules
{
    public const int MinLength = 2;
    public const int MaxLength = 40;

    /// <summary>The trimmed name, or null after adding one error under <paramref name="field"/>.</summary>
    public static string? Validate(string? raw, string field, ValidationErrors errors)
    {
        var name = (raw ?? "").Trim();
        if (name.Length == 0)
        {
            errors.Add(field, "Role name is required.");
            return null;
        }
        if (name.Length < MinLength || name.Length > MaxLength)
        {
            errors.Add(field, $"Role name must be {MinLength} to {MaxLength} characters.");
            return null;
        }
        if (!name.All(c => char.IsAsciiLetterOrDigit(c) || c == ' ' || c == '-'))
        {
            errors.Add(field, "Role name can contain only letters, digits, spaces and hyphens.");
            return null;
        }
        if (Roles.IsBuiltIn(name))
        {
            errors.Add(field, RoleMessages.NameTaken);
            return null;
        }
        return name;
    }
}
