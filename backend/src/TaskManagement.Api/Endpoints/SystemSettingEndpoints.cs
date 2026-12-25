using TaskManagement.Api.Common;
using TaskManagement.Application.Settings;
using TaskManagement.Domain.Auth;

namespace TaskManagement.Api.Endpoints;

public static class SystemSettingEndpoints
{
    // There is deliberately no DELETE route: settings can be edited but never removed.
    public static IEndpointRouteBuilder MapSystemSettings(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/settings").RequirePermission(Permissions.SystemConfig);
        group.MapGet("/", List);
        group.MapPost("/", Create);
        group.MapPut("/", Update);
        return app;
    }

    private static async Task<IResult> List(ListSettings listSettings) =>
        (await listSettings.ExecuteAsync()).ToOk();

    private static async Task<IResult> Create(CreateSettingRequest request, CreateSetting createSetting) =>
        (await createSetting.ExecuteAsync(request)).ToCreated(_ => "/api/admin/settings");

    private static async Task<IResult> Update(UpdateSettingsRequest request, UpdateSettings updateSettings) =>
        (await updateSettings.ExecuteAsync(request)).ToOk();
}
