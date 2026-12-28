using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.Settings;

namespace TaskManagement.Application.Calendar;

/// <summary>
/// Who can take over the days someone is assigned on. The question and the save both come through here, so nobody can be saved who
/// was not on offer.
/// </summary>
public sealed class LeaveCover(IAppDbContext db, IIdentityService identity, ISystemSettings settings)
{
    /// <summary>One entry for each day in the range that <paramref name="userId"/> has in this team, in order.</summary>
    public async Task<List<LeaveDayDto>> FindAsync(Guid teamId, string userId, DateOnly from, DateOnly to)
    {
        var first = new DateOnly(from.Year, from.Month, 1);
        var last = new DateOnly(to.Year, to.Month, 1).AddMonths(1).AddDays(-1);
        var assignments = await db.Assignments.AsNoTracking().Where(a => a.TeamId == teamId && a.Date >= first && a.Date <= last)
            .Select(a => new { a.UserId, a.Date }).ToListAsync();
        var booked = assignments.Where(a => a.UserId == userId && a.Date >= from && a.Date <= to).Select(a => a.Date).Order().ToList();
        if (booked.Count == 0) return [];

        var memberIds = await db.TeamMembers.Where(m => m.TeamId == teamId && m.UserId != userId).Select(m => m.UserId).ToListAsync();
        var accounts = await identity.ListUsersAsync();
        var names = CalendarRules.Names(accounts);
        var members = accounts.Where(a => a.IsActive && memberIds.Contains(a.Id)).Select(a => a.Id).ToList();
        // Off that day, or already assigned somewhere: in this team or in another.
        var taken = (await db.DaysOff.Where(d => members.Contains(d.UserId) && d.Date >= from && d.Date <= to).Select(d => new { d.UserId, d.Date })
                .Union(db.Assignments.Where(a => members.Contains(a.UserId) && a.Date >= from && a.Date <= to).Select(a => new { a.UserId, a.Date }))
                .ToListAsync()).Select(d => (d.UserId, d.Date)).ToHashSet();

        var perDay = assignments.ToLookup(a => a.Date);
        var totals = assignments.GroupBy(a => (a.UserId, a.Date.Year, a.Date.Month)).ToDictionary(g => g.Key, g => g.Count());
        var needed = settings.GetInt(SettingNames.MembersPerDay);
        var suggested = new Dictionary<(string, int, int), int>();
        return booked.Select(day =>
        {
            int Total(string id) => totals.GetValueOrDefault((id, day.Year, day.Month));
            int WithSuggested(string id) => Total(id) + suggested.GetValueOrDefault((id, day.Year, day.Month));
            var free = members.Where(id => !taken.Contains((id, day))).Select(id => new LeaveCandidateDto(id, names.NameOf(id), Total(id)))
                .OrderBy(c => c.Days).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.UserId, StringComparer.Ordinal).ToList();
            // A day that still has enough people without them needs nobody. Over several days the suggestions take turns.
            var suggestion = perDay[day].Count() > needed ? null : free.MinBy(c => WithSuggested(c.UserId))?.UserId;
            if (suggestion is not null)
            {
                var key = (suggestion, day.Year, day.Month);
                suggested[key] = suggested.GetValueOrDefault(key) + 1;
            }
            return new LeaveDayDto(day, free, suggestion);
        }).ToList();
    }

    /// <summary>Unexpected leave is for today and later: an earlier day is corrected on the calendar itself.</summary>
    internal static async Task<DaysOffRange> ReadAsync(DaysOffRequest request, Guid teamId, DateOnly today, ISystemSettings settings, IAppDbContext db, ValidationErrors errors)
    {
        var range = await DaysOffRange.ReadAsync(request, teamId, CalendarRules.LastDay(today, settings), db, errors);
        if (!errors.Any && range.From < today) errors.Add("from", "Choose today or later. Open an earlier day in the Scheduler to correct it.");
        return range;
    }
}
