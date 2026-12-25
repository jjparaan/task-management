using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Holidays;

/// <summary>The usual holidays of a year, to review before adding them. Stores nothing.</summary>
public sealed class GetUsualHolidays(IAppDbContext db)
{
    public async Task<Result<List<UsualHolidayDto>>> ExecuteAsync(int year)
    {
        if (!HolidayRules.ValidYear(year)) return new ValidationErrors().Add("year", "Choose a valid year.");
        var listed = await db.Holidays.Where(h => h.Date.Year == year).Select(h => h.Date).ToListAsync();
        return UsualHolidays.For(year).Select(h => new UsualHolidayDto(h.Date, h.Name, listed.Contains(h.Date))).ToList();
    }
}
