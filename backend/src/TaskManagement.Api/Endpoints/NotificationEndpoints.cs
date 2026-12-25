using System.Security.Claims;
using TaskManagement.Api.Common;
using TaskManagement.Application.Notifications;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Endpoints;

public static class NotificationEndpoints
{
    /// <summary>The bell, for those who change calendars; each use case then keeps to the teams the caller manages.</summary>
    public static IEndpointRouteBuilder MapNotifications(this IEndpointRouteBuilder app)
    {
        var bell = app.MapGroup("/api/notifications").RequirePermission(Permissions.CalendarManage);
        bell.MapGet("/", async (ClaimsPrincipal caller, GetNotifications getNotifications) =>
            (await getNotifications.ExecuteAsync(caller.ToCurrentUser())).ToOk());
        bell.MapPost("/read", async (NotificationReadRequest request, ClaimsPrincipal caller, MarkNotificationRead markRead) =>
            (await markRead.ExecuteAsync(request, caller.ToCurrentUser())).ToHttp(_ => Results.NoContent()));
        bell.MapPost("/read-all", async (ClaimsPrincipal caller, MarkAllNotificationsRead markAllRead) =>
            (await markAllRead.ExecuteAsync(caller.ToCurrentUser())).ToHttp(_ => Results.NoContent()));
        return app;
    }
}
