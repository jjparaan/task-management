using System.Security.Claims;
using TaskManagement.Api.Common;
using TaskManagement.Application.Calendar;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Endpoints;

public static class CalendarEndpoints
{
    /// <summary>The permission opens the module; <see cref="TeamAccess"/> then decides team by team.</summary>
    public static IEndpointRouteBuilder MapCalendar(this IEndpointRouteBuilder app)
    {
        var view = app.MapGroup("/api/calendar").RequirePermission(Permissions.CalendarView);
        view.MapGet("/teams", async (ClaimsPrincipal caller, GetCalendarTeams getCalendarTeams) =>
            (await getCalendarTeams.ExecuteAsync(caller.ToCurrentUser())).ToOk());
        view.MapGet("/{teamId:guid}", async (Guid teamId, ClaimsPrincipal caller, GetCalendar getCalendar, string? month = null) =>
            (await getCalendar.ExecuteAsync(teamId, month, caller.ToCurrentUser())).ToOk());

        var manage = app.MapGroup("/api/calendar/{teamId:guid}").RequirePermission(Permissions.CalendarManage);
        manage.MapPut("/days/{date}", async (Guid teamId, string date, UpdateCalendarDayRequest request, ClaimsPrincipal caller, UpdateCalendarDay updateCalendarDay) =>
            (await updateCalendarDay.ExecuteAsync(teamId, date, request, caller.ToCurrentUser())).ToHttp(_ => Results.NoContent()));
        manage.MapPut("/days", async (Guid teamId, MovePeopleRequest request, ClaimsPrincipal caller, MovePeople movePeople) =>
            (await movePeople.ExecuteAsync(teamId, request, caller.ToCurrentUser())).ToHttp(_ => Results.NoContent()));
        manage.MapPost("/days-off", async (Guid teamId, DaysOffRequest request, ClaimsPrincipal caller, AddDaysOff addDaysOff) =>
            (await addDaysOff.ExecuteAsync(teamId, request, caller.ToCurrentUser())).ToOk());
        manage.MapPost("/days-off/remove", async (Guid teamId, RemoveDaysOffRequest request, ClaimsPrincipal caller, RemoveDaysOff removeDaysOff) =>
            (await removeDaysOff.ExecuteAsync(teamId, request, caller.ToCurrentUser())).ToOk());
        manage.MapGet("/unexpected-leave", async (Guid teamId, ClaimsPrincipal caller, GetLeaveCover getLeaveCover, string? userId = null, string? from = null, string? to = null) =>
            (await getLeaveCover.ExecuteAsync(teamId, new DaysOffRequest(userId, from, to), caller.ToCurrentUser())).ToOk());
        manage.MapPost("/unexpected-leave", async (Guid teamId, UnexpectedLeaveRequest request, ClaimsPrincipal caller, AddUnexpectedLeave addUnexpectedLeave) =>
            (await addUnexpectedLeave.ExecuteAsync(teamId, request, caller.ToCurrentUser())).ToOk());
        manage.MapPost("/auto-assign/preview", async (Guid teamId, AutoAssignRequest request, ClaimsPrincipal caller, GetAutoAssignPreview getAutoAssignPreview) =>
            (await getAutoAssignPreview.ExecuteAsync(teamId, request, caller.ToCurrentUser())).ToOk());
        manage.MapPost("/auto-assign", async (Guid teamId, AutoAssignRequest request, ClaimsPrincipal caller, AutoAssign autoAssign) =>
            (await autoAssign.ExecuteAsync(teamId, request, caller.ToCurrentUser())).ToOk());
        manage.MapPost("/clear", async (Guid teamId, ClearMonthRequest request, ClaimsPrincipal caller, ClearMonth clearMonth) =>
            (await clearMonth.ExecuteAsync(teamId, request, caller.ToCurrentUser())).ToOk());
        return app;
    }
}
