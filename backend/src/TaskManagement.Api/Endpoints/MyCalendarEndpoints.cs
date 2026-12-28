using System.Security.Claims;
using TaskManagement.Api.Common;
using TaskManagement.Application.MyCalendar;

namespace TaskManagement.Api.Endpoints;

public static class MyCalendarEndpoints
{
    /// <summary>Everyone with an account has a calendar of their own, so there is no permission; each use case keeps to the caller's.</summary>
    public static IEndpointRouteBuilder MapMyCalendar(this IEndpointRouteBuilder app)
    {
        var mine = app.MapGroup("/api/my-calendar").RequireAuthorization();
        mine.MapGet("/", async (ClaimsPrincipal caller, GetMyCalendar getMyCalendar, string? month = null) =>
            (await getMyCalendar.ExecuteAsync(month, caller.ToCurrentUser())).ToOk());
        mine.MapPost("/entries", async (MyEntryRequest request, ClaimsPrincipal caller, AddMyEntry addMyEntry) =>
            (await addMyEntry.ExecuteAsync(request, caller.ToCurrentUser())).ToOk());
        mine.MapPut("/entries/{id:guid}", async (Guid id, MyEntryRequest request, ClaimsPrincipal caller, UpdateMyEntry updateMyEntry) =>
            (await updateMyEntry.ExecuteAsync(id, request, caller.ToCurrentUser())).ToOk());
        mine.MapDelete("/entries/{id:guid}", async (Guid id, ClaimsPrincipal caller, DeleteMyEntry deleteMyEntry, string? date = null) =>
            (await deleteMyEntry.ExecuteAsync(id, date, caller.ToCurrentUser())).ToHttp(_ => Results.NoContent()));
        return app;
    }
}
