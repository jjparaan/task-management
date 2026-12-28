using System.Security.Claims;
using TaskManagement.Api.Common;
using TaskManagement.Application.Notifications;

namespace TaskManagement.Api.Endpoints;

public static class NotificationEndpoints
{
    /// <summary>The bell, for everyone: their own reminders and, for those who manage teams, the empty months of these.</summary>
    public static IEndpointRouteBuilder MapNotifications(this IEndpointRouteBuilder app)
    {
        var bell = app.MapGroup("/api/notifications").RequireAuthorization();
        bell.MapGet("/", async (ClaimsPrincipal caller, GetNotifications getNotifications) =>
            (await getNotifications.ExecuteAsync(caller.ToCurrentUser())).ToOk());
        bell.MapPost("/read", async (NotificationReadRequest request, ClaimsPrincipal caller, MarkNotificationRead markRead) =>
            (await markRead.ExecuteAsync(request, caller.ToCurrentUser())).ToHttp(_ => Results.NoContent()));
        bell.MapPost("/reminders/read", async (ReminderReadRequest request, ClaimsPrincipal caller, MarkReminderRead markRead) =>
            (await markRead.ExecuteAsync(request, caller.ToCurrentUser())).ToHttp(_ => Results.NoContent()));
        bell.MapPost("/read-all", async (ClaimsPrincipal caller, MarkAllNotificationsRead markAllRead) =>
            (await markAllRead.ExecuteAsync(caller.ToCurrentUser())).ToHttp(_ => Results.NoContent()));
        return app;
    }
}
