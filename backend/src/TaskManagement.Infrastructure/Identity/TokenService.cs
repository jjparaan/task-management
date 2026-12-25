using System.Text;
using TaskManagement.Application.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace TaskManagement.Infrastructure.Identity;

/// <summary>Issues HMAC-SHA256 signed JWTs carrying <c>sub</c>, <c>username</c>, <c>name</c>, <c>stamp</c> (the security stamp) and one <c>role</c> per role.</summary>
public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider clock) : ITokenService
{
    public AccessToken Create(UserAccount user)
    {
        var jwt = options.Value;
        var expiresAt = clock.GetUtcNow().AddMinutes(jwt.ExpiryMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = user.Id,
                ["username"] = user.Username,
                ["name"] = user.FullName,
                ["role"] = user.Roles.ToArray(),
                // Checked on every request: the session ends when the account is deactivated, changes role or gets a new password.
                ["stamp"] = user.SecurityStamp,
            },
        };

        return new AccessToken(new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }
}
