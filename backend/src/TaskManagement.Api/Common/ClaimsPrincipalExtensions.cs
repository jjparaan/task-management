using System.Security.Claims;
using TaskManagement.Application.Abstractions;

namespace TaskManagement.Api.Common;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The caller as the use cases see it, read from the access token's claims (<c>sub</c>, <c>username</c>, <c>name</c>, <c>role</c>).</summary>
    public static CurrentUser ToCurrentUser(this ClaimsPrincipal principal) => new(
        principal.FindFirst("sub")?.Value,
        principal.FindFirst("username")?.Value,
        principal.FindFirst("name")?.Value,
        principal.FindAll("role").Select(c => c.Value).ToArray());
}
