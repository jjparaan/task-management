using TaskManagement.Api.Common;
using TaskManagement.Application.Holidays;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Endpoints;

public static class HolidayEndpoints
{
    public static IEndpointRouteBuilder MapHolidays(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/holidays").RequirePermission(Permissions.Holidays);
        group.MapGet("/", async (ListHolidays listHolidays, int? year = null) => (await listHolidays.ExecuteAsync(year)).ToOk());
        group.MapGet("/usual", async (int year, GetUsualHolidays getUsualHolidays) => (await getUsualHolidays.ExecuteAsync(year)).ToOk());
        group.MapPost("/", async (SaveHolidayRequest request, CreateHoliday createHoliday) =>
            (await createHoliday.ExecuteAsync(request)).ToCreated(holiday => $"/api/admin/holidays/{holiday.Id}"));
        group.MapPost("/bulk", async (AddHolidaysRequest request, AddHolidays addHolidays) => (await addHolidays.ExecuteAsync(request)).ToOk());
        group.MapPut("/{id:guid}", async (Guid id, SaveHolidayRequest request, UpdateHoliday updateHoliday) =>
            (await updateHoliday.ExecuteAsync(id, request)).ToOk());
        group.MapDelete("/{id:guid}", async (Guid id, DeleteHoliday deleteHoliday) => (await deleteHoliday.ExecuteAsync(id)).ToHttp(_ => Results.NoContent()));
        return app;
    }
}
