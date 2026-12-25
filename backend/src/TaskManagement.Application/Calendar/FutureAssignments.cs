using Microsoft.EntityFrameworkCore;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Calendar;

/// <summary>
/// The assignments after today that a change of team or account would remove. Today and earlier are history and always stay.
/// The caller holds the team lock, asks for confirmation when there are any, and removes them in its own save.
/// </summary>
public sealed class FutureAssignments(IAppDbContext db, TimeProvider clock)
{
    public async Task<List<Assignment>> FindAsync(IReadOnlyCollection<string> userIds, CancellationToken ct = default)
    {
        if (userIds.Count == 0) return [];
        var today = PhilippineTime.Today(clock);
        return await db.Assignments.Where(a => userIds.Contains(a.UserId) && a.Date > today).OrderBy(a => a.Date).ToListAsync(ct);
    }

    public void Remove(IEnumerable<Assignment> assignments) => db.Assignments.RemoveRange(assignments);

    /// <summary>The refusal that asks first, naming how many assignments go and on which dates.</summary>
    public static Result<T> Confirmation<T>(IReadOnlyCollection<Assignment> assignments) =>
        Result<T>.NeedsConfirmation(
            assignments.Count == 1 ? "This removes 1 later assignment." : $"This removes {assignments.Count} later assignments.",
            assignments.Select(a => a.Date).Distinct().Order().ToList());

    /// <summary>For the audit log: whose assignments went, and on which days.</summary>
    public static string Describe(IEnumerable<Assignment> assignments, Func<string, string> nameOf) =>
        string.Join("; ", assignments.GroupBy(a => a.UserId)
            .Select(g => (Name: nameOf(g.Key), Days: g.Select(a => a.Date).Order()))
            .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => $"{g.Name}: {string.Join(", ", g.Days.Select(AuditText.Day))}"));
}
