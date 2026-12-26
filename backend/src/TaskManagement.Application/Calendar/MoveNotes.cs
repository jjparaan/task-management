using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>Reads and stores the notes that go with dragged names: from where, to where, and why.</summary>
internal static class MoveNotes
{
    private const string Field = "notes";

    /// <summary>Only for the month and the people being saved. A reason is optional.</summary>
    public static List<MoveNote> Read(List<MoveNoteRequest>? notes, List<MovedDay> days, DateOnly today, IReadOnlyDictionary<string, string> names, ValidationErrors errors)
    {
        var read = new List<MoveNote>();
        if (days.Count == 0) return read;
        bool InReach(DateOnly date) => date >= today && (date.Year, date.Month) == (days[0].Date.Year, days[0].Date.Month);
        foreach (var note in notes ?? [])
        {
            var reason = string.IsNullOrWhiteSpace(note?.Reason) ? null : note.Reason.Trim();
            if (!PhilippineTime.TryParseDay(note?.From, out var from) || !PhilippineTime.TryParseDay(note!.To, out var to) || from == to || !InReach(from) || !InReach(to)
                || !names.ContainsKey(note.UserId ?? "") || (note.SwapWith is { } other && (other == note.UserId || !names.ContainsKey(other))))
                errors.Add(Field, "A move could not be read. Refresh the page and try again.");
            else if (reason?.Length > MoveNote.MaxReason) errors.Add(Field, $"Keep each reason to {MoveNote.MaxReason} characters.");
            else read.Add(new MoveNote { UserId = note.UserId!, From = from, To = to, SwapUserId = note.SwapWith, Reason = reason });
            if (errors.Any) return read;
        }
        return read;
    }

    public static void Store(this IAppDbContext db, List<MoveNote> notes, Guid teamId, CurrentUser caller, TimeProvider clock)
    {
        foreach (var note in notes) (note.TeamId, note.CreatedAt, note.CreatedBy) = (teamId, clock.GetUtcNow(), CalendarRules.By(caller));
        db.MoveNotes.AddRange(notes);
    }

    /// <summary>One line per reason for the audit log. The moves themselves are in the lines per day.</summary>
    public static ChangeSet AddTo(this List<MoveNote> notes, ChangeSet changes, IReadOnlyDictionary<string, string> names)
    {
        foreach (var note in notes.Where(n => n.Reason is not null))
            changes.Add(
                note.SwapUserId is { } other
                    ? $"Reason for swapping {names.NameOf(note.UserId)} and {names.NameOf(other)}"
                    : $"Reason for moving {names.NameOf(note.UserId)} to {AuditText.Day(note.To)}",
                null, note.Reason);
        return changes;
    }
}
