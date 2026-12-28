using System.Globalization;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;
using TaskManagement.Domain.MyCalendar;

namespace TaskManagement.Application.MyCalendar;

/// <summary>Checks what was sent and puts it on the entry, the same way for a new one and a changed one.</summary>
internal static class EntryInput
{
    private const string TimeFormat = "HH:mm";

    public static string? TimeText(TimeOnly? time) => time?.ToString(TimeFormat, CultureInfo.InvariantCulture);

    /// <param name="isNew">A new entry has no date yet; an existing one keeps a past date as long as it is not changed.</param>
    public static ValidationErrors Apply(MyEntryRequest request, CalendarEntry entry, bool isNew, DateOnly today)
    {
        var errors = new ValidationErrors();
        var title = request.Title?.Trim() ?? "";
        if (title.Length == 0) errors.Add("title", "Enter a title.");
        else if (title.Length > CalendarEntry.MaxTitle) errors.Add("title", $"Use up to {CalendarEntry.MaxTitle} characters.");
        var details = string.IsNullOrWhiteSpace(request.Details) ? null : request.Details.Trim();
        if (details?.Length > CalendarEntry.MaxDetails) errors.Add("details", $"Use up to {CalendarEntry.MaxDetails:N0} characters.");

        var isReminder = entry.Kind == EntryKind.Reminder;
        if (!TryDay(request.Date, out var date)) errors.Add("date", "Choose a date.");
        else if (isReminder && date < today && (isNew || date != entry.Date)) errors.Add("date", "Choose today or later.");

        TimeOnly? time = null;
        DateOnly? until = null;
        var repeat = RepeatRule.None;
        var daysBefore = 0;
        if (isReminder)
        {
            if (!string.IsNullOrEmpty(request.Time))
            {
                if (TimeOnly.TryParseExact(request.Time, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) time = parsed;
                else errors.Add("time", "Enter a time.");
            }
            daysBefore = request.DaysBefore ?? 0;
            if (daysBefore is < 0 or > CalendarEntry.MaxDaysBefore) errors.Add("daysBefore", $"Choose 0 to {CalendarEntry.MaxDaysBefore} days before.");
            repeat = request.Repeat ?? RepeatRule.None;
            if (!Enum.IsDefined(repeat)) errors.Add("repeat", "Choose how it repeats.");
            if (repeat != RepeatRule.None && !string.IsNullOrEmpty(request.Until))
            {
                if (!TryDay(request.Until, out var last)) errors.Add("until", "Choose a date.");
                else if (last < date) errors.Add("until", "Choose the reminder's date or later.");
                else until = last;
            }
        }
        if (errors.Any) return errors;

        (entry.Title, entry.Details, entry.Date) = (title, details, date);
        (entry.Time, entry.DaysBefore, entry.Repeat, entry.Until) = (time, daysBefore, repeat, until);
        return errors;
    }

    private static bool TryDay(string? text, out DateOnly day) =>
        PhilippineTime.TryParseDay(text, out day) && day.Year is >= UsualHolidays.MinYear and <= UsualHolidays.MaxYear;
}
