using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;

namespace TaskManagement.Application.Holidays;

/// <summary>Changes a holiday's date or name.</summary>
public sealed class UpdateHoliday(IAppDbContext db, IAuditLog audit)
{
    public async Task<Result<HolidayDto>> ExecuteAsync(Guid id, SaveHolidayRequest request)
    {
        var holiday = await db.Holidays.SingleOrDefaultAsync(h => h.Id == id);
        if (holiday is null) return Result<HolidayDto>.NotFound();

        var errors = new ValidationErrors();
        var (date, name) = HolidayRules.Read(request, errors);
        if (!errors.Any && await db.Holidays.AnyAsync(h => h.Date == date && h.Id != id)) errors.Add("date", HolidayRules.DateTaken);
        if (errors.Any) return errors;

        var changes = new ChangeSet().Add("Date", AuditText.Day(holiday.Date), AuditText.Day(date)).Add("Name", holiday.Name, name);
        if (changes.Any)
        {
            (holiday.Date, holiday.Name) = (date, name);
            audit.Record(new AuditRecord(
                AuditAreas.Holidays, "holiday.updated", $"Edited holiday {name}, {AuditText.Day(date)}", "Holiday", id.ToString(), name, changes.ToList()));
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return Result<HolidayDto>.NotFound(); // deleted in the meantime
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                return errors.Add("date", HolidayRules.DateTaken);
            }
        }
        return new HolidayDto(id, date, name);
    }
}
