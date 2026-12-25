using TaskManagement.Application.Abstractions;

namespace TaskManagement.Api.Common;

/// <summary>The signed-in caller of the current HTTP request, for the audit log.</summary>
public sealed class HttpCurrentActor(IHttpContextAccessor accessor) : ICurrentActor
{
    public CurrentUser? Current =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user.ToCurrentUser() : null;

    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
