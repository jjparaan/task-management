using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using Microsoft.Extensions.Logging;

namespace TaskManagement.Application.Auth;

public record LoginRequest(string Username, string Password);

public record LoginResponse(
    string AccessToken, DateTimeOffset ExpiresAt, string Id, string Username, string FullName, string[] Roles, string[] Permissions);

/// <summary>Exchanges a username and password for an access token, the account's roles and its current permissions.</summary>
public sealed class Login(
    IIdentityService identity, ITokenService tokens, IPermissionStore permissions, IAuditLog audit, ILogger<Login> logger)
{
    private const int MaxAttemptedUsername = 100;

    public const string InvalidCredentialsMessage = "Invalid username or password.";
    public const string AccountLockedMessage = "Your account is locked after 3 failed sign-in attempts. Please contact an administrator to unlock it.";

    public async Task<Result<LoginResponse>> ExecuteAsync(LoginRequest request)
    {
        var errors = new ValidationErrors();
        if (string.IsNullOrWhiteSpace(request.Username)) errors.Add("username", "Username is required.");
        if (string.IsNullOrEmpty(request.Password)) errors.Add("password", "Password is required.");
        if (errors.Any) return errors;

        // Unknown, inactive and wrong-password accounts all get the same answer. A locked account is told it is locked, so the
        // person knows why even the right password no longer works (and that an administrator can fix it).
        var username = request.Username.Trim();
        var check = await identity.CheckCredentialsAsync(username, request.Password);

        // Every outcome is recorded at once (a sign-in has no other save). Only the attempted username goes into an entry,
        // never the password; the client address comes from the audit log itself.
        var attempted = username.Length > MaxAttemptedUsername ? username[..MaxAttemptedUsername] : username;
        if (check.IsLockedOut)
        {
            await audit.TryRecordAndSaveAsync(logger, new AuditRecord(
                AuditAreas.SignIn, "auth.locked_out", $"Account locked after failed sign-ins: \"{attempted}\"", Username: attempted));
            return Result<LoginResponse>.Forbidden(AccountLockedMessage);
        }
        if (check.User is not { } user)
        {
            await audit.TryRecordAndSaveAsync(logger, new AuditRecord(
                AuditAreas.SignIn, "auth.login_failed", $"Failed sign-in for \"{attempted}\"", Username: attempted));
            return Result<LoginResponse>.Unauthorized(InvalidCredentialsMessage);
        }

        await audit.TryRecordAndSaveAsync(logger, new AuditRecord(
            AuditAreas.SignIn, "auth.login", "Signed in", Username: user.Username),
            new CurrentUser(user.Id, user.Username, user.FullName, user.Roles));

        var token = tokens.Create(user);
        return new LoginResponse(
            token.Token, token.ExpiresAt, user.Id, user.Username, user.FullName, user.Roles, permissions.For(user.Roles));
    }
}
