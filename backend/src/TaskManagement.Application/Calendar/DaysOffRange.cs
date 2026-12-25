using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>One team member and a run of days, read and checked the same way for adding and removing days off.</summary>
internal sealed record DaysOffRange(string UserId, DateOnly From, DateOnly To)
{
    private const int MaxDays = 90;

    public string Text => From == To ? AuditText.Day(From) : $"{AuditText.Day(From)} to {AuditText.Day(To)}";

    public IEnumerable<DateOnly> Days => Enumerable.Range(0, To.DayNumber - From.DayNumber + 1).Select(From.AddDays);

    public static async Task<DaysOffRange> ReadAsync(DaysOffRequest request, Guid teamId, DateOnly lastDay, IAppDbContext db, ValidationErrors errors)
    {
        var userId = request.UserId ?? "";
        if (!await db.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == userId)) errors.Add("userId", "Choose someone in this team.");

        var hasFrom = PhilippineTime.TryParseDay(request.From, out var from) && from.Year >= UsualHolidays.MinYear;
        if (!hasFrom) errors.Add("from", "Choose a date.");
        var to = from;
        var hasTo = string.IsNullOrWhiteSpace(request.To) || PhilippineTime.TryParseDay(request.To, out to);
        if (!hasTo) errors.Add("to", "Choose a date.");
        if (hasFrom && hasTo)
        {
            if (to < from) errors.Add("to", "The last day is before the first.");
            else if (to.DayNumber - from.DayNumber >= MaxDays) errors.Add("to", $"Choose up to {MaxDays} days at a time.");
            else if (to > lastDay) errors.Add("to", CalendarRules.TooFar(lastDay));
        }
        return new DaysOffRange(userId, from, to);
    }
}
