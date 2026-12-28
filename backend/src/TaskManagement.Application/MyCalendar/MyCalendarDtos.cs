using TaskManagement.Domain.MyCalendar;

namespace TaskManagement.Application.MyCalendar;

/// <param name="Month"><c>yyyy-MM</c>.</param>
/// <param name="DefaultDaysBefore">What a new reminder starts with, from System Config.</param>
public sealed record MyCalendarDto(string Month, DateOnly Today, int DefaultDaysBefore, IReadOnlyList<MyDayDto> Days, IReadOnlyList<MyEntryDto> Entries);

/// <param name="TeamName">The team the caller is assigned to that day in the Scheduler, or null.</param>
public sealed record MyDayDto(DateOnly Date, bool IsWeekend, string? Holiday, string? TeamName, bool DayOff);

/// <summary>An entry on one of its dates. A repeating one is listed once per date.</summary>
/// <param name="FirstDate">The date it was saved with; <paramref name="Date"/> differs from it only when it repeats.</param>
/// <param name="Time"><c>HH:mm</c>, or null.</param>
public sealed record MyEntryDto(
    Guid Id, EntryKind Kind, string Title, string? Details, DateOnly Date, DateOnly FirstDate, string? Time, int DaysBefore, RepeatRule Repeat, DateOnly? Until);

/// <summary>What is after <see cref="Date"/> counts for a reminder only. The kind cannot be changed later.</summary>
public sealed record MyEntryRequest(
    EntryKind? Kind, string? Title, string? Details, string? Date, string? Time = null, int? DaysBefore = null, RepeatRule? Repeat = null, string? Until = null);

public sealed record MyEntrySavedDto(Guid Id);
