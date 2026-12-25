using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>Works out a plan to look at before saving. Stores nothing.</summary>
public sealed class GetAutoAssignPreview(TeamAccess access, AutoAssignBuilder builder)
{
    public async Task<Result<AutoAssignPreviewDto>> ExecuteAsync(Guid teamId, AutoAssignRequest request, CurrentUser caller)
    {
        if (await access.ForAsync(teamId, caller) is not { } reach) return Result<AutoAssignPreviewDto>.NotFound();
        if (!reach.CanManage) return Result<AutoAssignPreviewDto>.Forbidden(TeamAccess.ViewOnly);

        var built = await builder.BuildAsync(teamId, request);
        if (!built.IsSuccess) return built.As<AutoAssignPreviewDto>();
        var plan = built.Value;
        PlannedPersonDto Person(DateOnly date, string userId) => new(date, userId, plan.Names.NameOf(userId));
        return new AutoAssignPreviewDto(
            plan.Fingerprint, plan.Added.Select(a => Person(a.Date, a.UserId)).ToList(), plan.Removed.Select(a => Person(a.Date, a.UserId)).ToList(),
            plan.ShortDays.ToList(), plan.Totals);
    }
}
