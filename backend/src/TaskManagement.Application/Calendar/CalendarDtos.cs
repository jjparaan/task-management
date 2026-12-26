using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <param name="IsMine">The caller is in the team or leads it: the team to open first.</param>
public record CalendarTeamDto(Guid Id, string Name, bool CanManage, bool IsMine);

public record CalendarPersonDto(string UserId, string Name, AssignmentSource Source);

/// <param name="DaysOff">Who is off, by user id; null for someone who may only view (members do not see each other's days off).</param>
/// <param name="OnLeave">Those of <c>DaysOff</c> whose leave was unexpected; null in the same case.</param>
public record CalendarDayDto(DateOnly Date, bool IsWeekend, string? Holiday, List<CalendarPersonDto> People, List<string>? DaysOff, List<string>? OnLeave);

/// <param name="CanAssign">An active member of the team. Others are listed because they have a day in this month.</param>
public record CalendarMemberDto(string UserId, string Name, bool CanAssign, int Days, int SpecialDays);

/// <summary>A name that was moved by hand, and why.</summary>
/// <param name="SwapWith">Who went the other way, if they traded places.</param>
public record MoveNoteDto(Guid Id, string UserId, string Name, DateOnly From, DateOnly To, string? SwapWith, string? SwapName, string? Reason, string By, DateTimeOffset At);

/// <param name="LastDay">The last day anyone can be assigned (a setting).</param>
/// <param name="Notes">Oldest first; null for someone who may only view, because a reason can be private.</param>
public record CalendarDto(
    Guid TeamId, string TeamName, string Month, DateOnly Today, DateOnly LastDay, bool CanManage, int MembersPerDay,
    List<CalendarDayDto> Days, List<CalendarMemberDto> Members, List<MoveNoteDto>? Notes);

/// <param name="ExpectedUserIds">Who was on the day when the caller opened it; the save is refused if that is no longer so.</param>
public record UpdateCalendarDayRequest(List<string>? UserIds, List<string>? ExpectedUserIds);

/// <param name="ExpectedUserIds">Who the caller saw on the day before their changes, the plan's people included.</param>
public record DayPeopleRequest(string? Date, List<string>? UserIds, List<string>? ExpectedUserIds);

/// <param name="SwapWith">Who went the other way; null for a plain move.</param>
/// <param name="Reason">Optional.</param>
public record MoveNoteRequest(string? UserId, string? From, string? To, string? SwapWith = null, string? Reason = null);

public record MovePeopleRequest(List<DayPeopleRequest>? Days, List<MoveNoteRequest>? Notes = null);

/// <param name="To">Blank for a single day.</param>
/// <param name="Confirm">Go ahead although the person is already assigned on some of the days.</param>
public record DaysOffRequest(string? UserId, string? From, string? To, bool Confirm = false);

public record RemoveDaysOffRequest(string? UserId, List<string>? Dates);

public record DaysOffSavedDto(int Days);

/// <param name="Days">How many days they have in that month in this team.</param>
public record LeaveCandidateDto(string UserId, string Name, int Days);

/// <param name="Free">Who can take the day over, fewest days first.</param>
/// <param name="SuggestedUserId">Null when nobody is free, or when the day has enough people without the one on leave.</param>
public record LeaveDayDto(DateOnly Date, List<LeaveCandidateDto> Free, string? SuggestedUserId);

/// <param name="UserId">Null to leave the place empty.</param>
public record LeaveCoverRequest(string? Date, string? UserId);

/// <param name="Covers">One for each day the person was shown as assigned.</param>
public record UnexpectedLeaveRequest(string? UserId, string? From, string? To, List<LeaveCoverRequest>? Covers);

public record LeaveSavedDto(int Days, int Covered);

public enum AutoAssignMode
{
    /// <summary>Keeps everyone and fills the days that are short.</summary>
    FillEmpty,

    /// <summary>Also takes back what an earlier auto-assign placed after today; days set by hand stay.</summary>
    /// <remarks>Shown as "Redo auto-assigned days".</remarks>
    StartOver,
}

/// <param name="Fingerprint">From the preview; needed to save, so what is saved is what was shown.</param>
/// <param name="Moves">Days of the plan that were changed by hand before saving. The preview does not look at them.</param>
/// <param name="Notes">What those changes were, and why.</param>
public record AutoAssignRequest(
    string? Month, bool IncludeWeekends, bool IncludeHolidays, AutoAssignMode Mode, string? Fingerprint = null, List<DayPeopleRequest>? Moves = null,
    List<MoveNoteRequest>? Notes = null);

public record PlannedPersonDto(DateOnly Date, string UserId, string Name);

public record PlanTotalDto(string UserId, string Name, int DaysBefore, int Days, int SpecialDays);

public record AutoAssignPreviewDto(
    string Fingerprint, List<PlannedPersonDto> Added, List<PlannedPersonDto> Removed, List<ShortDay> ShortDays, List<PlanTotalDto> Totals);

public record AutoAssignSavedDto(int Added, int Removed);

/// <summary><c>Expected</c> is how many assignments the person was told would go.</summary>
public record ClearMonthRequest(string? Month, int? Expected);

public record MonthClearedDto(int Removed);
