using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;

namespace TaskManagement.Application.Holidays;

/// <summary>Takes a holiday off the list.</summary>
public sealed class DeleteHoliday(IAppDbContext db, IAuditLog audit)
{
    public async Task<Result<HolidayDto>> ExecuteAsync(Guid id)
    {
        var holiday = await db.Holidays.SingleOrDefaultAsync(h => h.Id == id);
        if (holiday is null) return Result<HolidayDto>.NotFound();

        db.Holidays.Remove(holiday);
        audit.Record(new AuditRecord(
            AuditAreas.Holidays, "holiday.deleted", $"Deleted holiday {holiday.Name}, {AuditText.Day(holiday.Date)}", "Holiday", id.ToString(), holiday.Name));
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result<HolidayDto>.NotFound(); // someone else deleted it first
        }
        return new HolidayDto(id, holiday.Date, holiday.Name);
    }
}
