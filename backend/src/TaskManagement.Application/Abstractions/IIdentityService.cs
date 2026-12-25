namespace TaskManagement.Application.Abstractions;

/// <summary>An account as the use cases see it: no password hash, no Identity types.</summary>
public sealed record UserAccount(
    string Id, string Username, string FullName, string[] Roles, bool IsActive = true, string SecurityStamp = "",
    bool IsLockedOut = false);

/// <summary>The outcome of a sign-in attempt: the account when it succeeded, and whether the account is locked.</summary>
public sealed record CredentialCheck(UserAccount? User, bool IsLockedOut = false)
{
    // Named argument: a bare `new(null)` would pick the record's copy constructor.
    public static readonly CredentialCheck Failed = new(User: null);
}

/// <summary>Why the identity store refused an operation (e.g. code <c>PasswordTooShort</c>).</summary>
public sealed record IdentityFailure(string Code, string Description);

/// <summary>The created account, or the reasons it could not be created.</summary>
public sealed record CreateUserOutcome(UserAccount? User, IReadOnlyList<IdentityFailure> Failures)
{
    public bool Succeeded => User is not null;
}

/// <summary>The outcome of a role write in the identity store.</summary>
public enum RoleWrite
{
    Done,
    NotFound,

    /// <summary>Another role already has that name (ignoring case).</summary>
    NameTaken,

    /// <summary>The role was changed or deleted by someone else between the read and the write (a concurrency failure).</summary>
    Conflict,
}

/// <summary>The user and role store (ASP.NET Core Identity in Infrastructure).</summary>
public interface IIdentityService
{
    /// <summary>
    /// Checks a username and password, doing the lockout bookkeeping: a wrong password counts as a failed attempt and a
    /// correct one resets the count. <see cref="CredentialCheck.User"/> is null for an unknown, inactive, locked or wrong
    /// account; those responses take as long as a real password check so they cannot be told apart by timing.
    /// <see cref="CredentialCheck.IsLockedOut"/> says the account is locked (or this attempt just locked it), so the person
    /// can be told why they cannot sign in.
    /// </summary>
    Task<CredentialCheck> CheckCredentialsAsync(string username, string password);

    /// <summary>Every account with its roles, ordered by username.</summary>
    Task<IReadOnlyList<UserAccount>> ListUsersAsync();

    /// <summary>Creates an account (the store applies its password and username rules) and gives it <paramref name="role"/>.</summary>
    Task<CreateUserOutcome> CreateUserAsync(string username, string fullName, string password, string role);

    /// <summary>The account with this id, or null.</summary>
    Task<UserAccount?> FindUserAsync(string id);

    /// <summary>
    /// Changes the full name, the single role and the active flag of an account. A change of role or of the active flag ends
    /// the account's current sign-ins (its security stamp changes). Returns the updated account, or null when it does not exist.
    /// </summary>
    Task<UserAccount?> UpdateUserAsync(string id, string fullName, string role, bool isActive);

    /// <summary>
    /// Sets a new password without needing the old one and ends the account's current sign-ins. Empty when it worked, otherwise
    /// the store's reasons (e.g. code <c>PasswordTooShort</c>); null when the account does not exist.
    /// </summary>
    Task<IReadOnlyList<IdentityFailure>?> ResetPasswordAsync(string id, string newPassword);

    /// <summary>
    /// Lifts a lockout (too many wrong passwords in a row) and clears the failed-attempt count. Returns the updated account, or
    /// null when it does not exist. Resetting a password does not do this.
    /// </summary>
    Task<UserAccount?> UnlockUserAsync(string id);

    /// <summary>
    /// Whether a signed-in session is still allowed: the account exists, is active and its security stamp is the one the
    /// session was issued with. Checked on every authenticated request so that deactivating an account, changing its role or
    /// resetting its password ends the session at once instead of when the token expires.
    /// </summary>
    Task<bool> IsSessionCurrentAsync(string id, string securityStamp);

    /// <summary>How many accounts hold each role, by role name (roles nobody holds are absent).</summary>
    Task<IReadOnlyDictionary<string, int>> CountUsersByRoleAsync();

    /// <summary>Every stored role name (built-in and custom), in no particular order.</summary>
    Task<IReadOnlyList<string>> ListRoleNamesAsync();

    /// <summary>
    /// Creates a role: <see cref="RoleWrite.Done"/>, or <see cref="RoleWrite.NameTaken"/> when the name exists ignoring case,
    /// or <see cref="RoleWrite.Conflict"/> when the store reports a concurrency failure.
    /// </summary>
    Task<RoleWrite> CreateRoleAsync(string name);

    /// <summary>
    /// Deletes the role (matched ignoring case). The caller has already checked that nobody holds it. Reports
    /// <see cref="RoleWrite.Conflict"/> when the role was changed by someone else since it was read.
    /// </summary>
    Task<RoleWrite> DeleteRoleAsync(string name);
}
