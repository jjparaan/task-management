using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Holidays;

/// <summary>Adds several holidays at once (the reviewed usual ones), skipping dates already listed. One audit entry for all.</summary>
public sealed class AddHolidays(IAppDbContext db, IAuditLog audit)
{
    private const int Max = 50;

    public async Task<Result<AddedHolidaysDto>> ExecuteAsync(AddHolidaysRequest request)
    {
        var errors = new ValidationErrors();
        var items = request.Holidays ?? [];
        if (items.Count is 0 or > Max) return errors.Add("holidays", $"Choose 1 to {Max} holidays.");

        var holidays = items.Select((item, i) => HolidayRules.Read(item, errors, $"holidays[{i}].")).ToList();
        if (errors.Any) return errors;

        var dates = holidays.Select(h => h.Date).ToList();
        var listed = await db.Holidays.Where(h => dates.Contains(h.Date)).Select(h => h.Date).ToListAsync();
        var added = holidays.Where(h => !listed.Contains(h.Date)).DistinctBy(h => h.Date).OrderBy(h => h.Date).ToList();
        if (added.Count == 0) return new AddedHolidaysDto(0, items.Count);

        db.Holidays.AddRange(added.Select(h => new Holiday { Date = h.Date, Name = h.Name }));
        var changes = new ChangeSet();
        foreach (var (date, name) in added) changes.Add(AuditText.Day(date), null, name);
        audit.Record(new AuditRecord(
            AuditAreas.Holidays, "holiday.created", added.Count == 1 ? "Added 1 holiday" : $"Added {added.Count} holidays", "Holiday", Changes: changes.ToList()));
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return Result<AddedHolidaysDto>.Conflict("Someone else changed the holiday list at the same moment. Try again.");
        }
        return new AddedHolidaysDto(added.Count, items.Count - added.Count);
    }
}
