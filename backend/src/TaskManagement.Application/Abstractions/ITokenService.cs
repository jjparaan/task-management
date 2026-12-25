namespace TaskManagement.Application.Abstractions;

/// <summary>A signed access token and when it stops being valid.</summary>
public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>Issues access tokens (JWT in Infrastructure).</summary>
public interface ITokenService
{
    AccessToken Create(UserAccount user);
}
