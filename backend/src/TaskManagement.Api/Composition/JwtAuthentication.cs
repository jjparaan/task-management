using System.Text;
using TaskManagement.Application.Abstractions;
using TaskManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace TaskManagement.Api.Composition;

/// <summary>
/// Part of the composition root: validates the bearer tokens that Infrastructure's token service issues, with the same
/// <see cref="JwtOptions"/>.
/// </summary>
public static class JwtAuthentication
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        // Configured through options so the signing key is read lazily (tests override configuration after Program starts).
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.Events = new JwtBearerEvents
                {
                    // A valid signature is not enough: the account must still exist, be active and keep the security stamp the
                    // token was issued with, so deactivating it, changing its role or resetting its password ends the session now.
                    OnTokenValidated = async context =>
                    {
                        var id = context.Principal?.FindFirst("sub")?.Value;
                        var stamp = context.Principal?.FindFirst("stamp")?.Value;
                        var identity = context.HttpContext.RequestServices.GetRequiredService<IIdentityService>();
                        if (id is null || stamp is null || !await identity.IsSessionCurrentAsync(id, stamp))
                            context.Fail("The session has ended.");
                    },
                };
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    NameClaimType = "sub",
                    RoleClaimType = "role",
                };
            });
        return services;
    }
}
