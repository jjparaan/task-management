using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Calendar;

/// <summary>Before unexpected leave is saved: the days the person is assigned on, and who is free to cover each.</summary>
public sealed class GetLeaveCover(IAppDbContext db, TeamAccess access, ISystemSettings settings, TimeProvider clock, LeaveCover cover)
{
    public async Task<Result<List<LeaveDayDto>>> ExecuteAsync(Guid teamId, DaysOffRequest request, CurrentUser caller)
    {
        if (await access.ForAsync(teamId, caller) is not { } reach) return Result<List<LeaveDayDto>>.NotFound();
        if (!reach.CanManage) return Result<List<LeaveDayDto>>.Forbidden(TeamAccess.ViewOnly);

        var errors = new ValidationErrors();
        var range = await LeaveCover.ReadAsync(request, teamId, PhilippineTime.Today(clock), settings, db, errors);
        if (errors.Any) return errors;
        return await cover.FindAsync(teamId, range.UserId, range.From, range.To);
    }
}
