using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Holidays;

/// <summary>Adds one holiday. Saved assignments never change when the list does.</summary>
public sealed class CreateHoliday(IAppDbContext db, IAuditLog audit)
{
    public async Task<Result<HolidayDto>> ExecuteAsync(SaveHolidayRequest request)
    {
        var errors = new ValidationErrors();
        var (date, name) = HolidayRules.Read(request, errors);
        if (!errors.Any && await db.Holidays.AnyAsync(h => h.Date == date)) errors.Add("date", HolidayRules.DateTaken);
        if (errors.Any) return errors;

        var holiday = new Holiday { Date = date, Name = name };
        db.Holidays.Add(holiday);
        audit.Record(new AuditRecord(
            AuditAreas.Holidays, "holiday.created", $"Added holiday {name}, {AuditText.Day(date)}", "Holiday", holiday.Id.ToString(), name));
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return errors.Add("date", HolidayRules.DateTaken);
        }
        return new HolidayDto(holiday.Id, date, name);
    }
}
