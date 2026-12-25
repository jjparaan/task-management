using TaskManagement.Application.Abstractions;
using TaskManagement.Domain.Auth;
using Microsoft.AspNetCore.Authorization;

namespace TaskManagement.Api.Common;

public sealed class PermissionRequirement(params string[] permissions) : IAuthorizationRequirement
{
    /// <summary>Holding any one of these is enough.</summary>
    public string[] AnyOf { get; } = permissions;
}

/// <summary>Grants when any of the caller's roles (the JWT <c>role</c> claims) has one of the permissions, judged live from the permission store.</summary>
public sealed class PermissionHandler(IPermissionStore permissions) : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var roles = context.User.FindAll("role").Select(c => c.Value);
        if (requirement.AnyOf.Any(p => permissions.Has(roles, p))) context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

public static class PermissionPolicy
{
    /// <summary>The name of the authorization policy that requires the permission <paramref name="key"/>.</summary>
    public static string Name(string key) => "permission:" + key;

    /// <summary>
    /// One policy per registered permission; whether a caller holds it is decided live by <see cref="PermissionHandler"/>.
    /// </summary>
    public static IServiceCollection AddPermissionPolicies(this IServiceCollection services)
    {
        services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
        services.AddAuthorization(options =>
        {
            foreach (var permission in Permissions.All)
                options.AddPolicy(Name(permission.Key), p => p
                    .RequireAuthenticatedUser()
                    .AddRequirements(new PermissionRequirement(permission.Key)));
        });
        return services;
    }
}

public static class PermissionEndpointExtensions
{
    /// <summary>Requires a signed-in caller whose roles hold <paramref name="permission"/> (401 when anonymous, 403 without it).</summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(PermissionPolicy.Name(permission));
}
