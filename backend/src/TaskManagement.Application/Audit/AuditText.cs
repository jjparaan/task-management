using System.Globalization;

namespace TaskManagement.Application.Audit;

/// <summary>How days read in an audit summary: the same on every machine, whatever its culture.</summary>
internal static class AuditText
{
    /// <summary>A day as the app shows it, for example <c>Mon, Dec 21, 2026</c>.</summary>
    public static string Day(DateOnly day) => day.ToString("ddd, MMM d, yyyy", CultureInfo.InvariantCulture);

    /// <summary>A day for a before/after pair, as the API carries it: <c>yyyy-MM-dd</c>.</summary>
    public static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
