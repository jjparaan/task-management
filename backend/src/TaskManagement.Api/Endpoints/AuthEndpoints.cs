using System.Security.Claims;
using TaskManagement.Api.Common;
using TaskManagement.Application.Auth;

namespace TaskManagement.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuth(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth");
        group.MapPost("/login", LoginAsync).AllowAnonymous().RequireRateLimiting(RateLimitPolicies.Login);
        group.MapGet("/me", Me).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, Login login) =>
        (await login.ExecuteAsync(request)).ToOk();

    private static IResult Me(ClaimsPrincipal principal, GetMe getMe) =>
        getMe.Execute(principal.ToCurrentUser()).ToOk();
}
