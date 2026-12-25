using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;

namespace TaskManagement.Application.Holidays;

/// <summary>The holiday list in date order, for one year or all of it.</summary>
public sealed class ListHolidays(IAppDbContext db)
{
    public async Task<Result<List<HolidayDto>>> ExecuteAsync(int? year)
    {
        if (year is { } y && !HolidayRules.ValidYear(y)) return new ValidationErrors().Add("year", "Choose a valid year.");
        return await db.Holidays.AsNoTracking().Where(h => year == null || h.Date.Year == year)
            .OrderBy(h => h.Date).Select(h => new HolidayDto(h.Id, h.Date, h.Name)).ToListAsync();
    }
}
