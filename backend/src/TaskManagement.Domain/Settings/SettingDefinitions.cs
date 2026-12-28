using System.Globalization;

namespace TaskManagement.Domain.Settings;

/// <summary>Names of the built-in settings (the ones the code actually reads).</summary>
public static class SettingNames
{
    public const string MembersPerDay = "scheduler_members_per_day";
    public const string FairnessMonths = "scheduler_fairness_months";
    public const string LeaveLowersShare = "scheduler_leave_lowers_share";
    public const string MaxMonthsAhead = "scheduler_max_months_ahead";
    public const string EmptyMonthDays = "notification_empty_month_days";
    public const string ReminderDaysBefore = "reminder_default_days_before";
    public const string NotificationReadHours = "notification_read_retention_hours";
    public const string AuditPageSize = "audit_page_size";
}

public enum SettingKind
{
    Integer,
    Decimal,

    /// <summary>A comma-separated list of whole numbers .</summary>
    IntegerList,

    /// <summary>Free text that may be empty; <see cref="SettingDefinition.Max"/> is the most characters allowed.</summary>
    Text,
}

/// <summary>A built-in setting: its default, its type, the range a value must fall in and the remarks it is seeded with.</summary>
public sealed record SettingDefinition(
    string Name, string DefaultValue, SettingKind Kind, decimal Min, decimal Max, string Remarks)
{
    /// <summary>The most distinct numbers an <see cref="SettingKind.IntegerList"/> value may hold.</summary>
    public const int MaxListItems = 6;

    /// <summary>The message shown when a value is not a number in range, e.g. "Enter a whole number from 1 to 999."</summary>
    public string RangeMessage => Kind == SettingKind.IntegerList
        ? $"Enter 1 to {MaxListItems} whole numbers from {Format(Min)} to {Format(Max)}, separated by commas."
        : Kind == SettingKind.Text
        ? $"Value must be {Format(Max)} characters or fewer."
        : $"Enter {(Kind == SettingKind.Integer ? "a whole number" : "a number")} from {Format(Min)} to {Format(Max)}.";

    /// <summary>
    /// The distinct numbers of an <see cref="SettingKind.IntegerList"/> value, ascending, or null when the text is not
    /// 1 to <see cref="MaxListItems"/> whole numbers (digits only, spaces around each allowed) that each fall in range.
    /// </summary>
    public IReadOnlyList<int>? ParseList(string value)
    {
        var numbers = new SortedSet<int>();
        foreach (var part in value.Split(','))
        {
            if (!int.TryParse(part.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                || number < Min || number > Max)
                return null;
            numbers.Add(number);
        }
        return numbers.Count is >= 1 and <= MaxListItems ? numbers.ToList() : null;
    }

    /// <summary>
    /// Parses <paramref name="value"/> in the invariant culture and checks the range. On success returns the canonical
    /// text to store (e.g. "010" becomes "10"); otherwise <paramref name="error"/> says what is wrong.
    /// </summary>
    public bool TryNormalize(string value, out string canonical, out string? error)
    {
        canonical = value;
        error = null;
        if (Kind == SettingKind.Text)
        {
            canonical = value.Trim();
            if (canonical.Length <= Max) return true;
            error = RangeMessage;
            return false;
        }

        if (Kind == SettingKind.IntegerList)
        {
            if (ParseList(value) is { } list)
            {
                canonical = string.Join(',', list.Select(n => n.ToString(CultureInfo.InvariantCulture)));
                return true;
            }
            error = RangeMessage;
            return false;
        }

        if (Kind == SettingKind.Integer)
        {
            if (int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var whole)
                && whole >= Min && whole <= Max)
            {
                canonical = whole.ToString(CultureInfo.InvariantCulture);
                return true;
            }
        }
        else if (decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
                 && number >= Min && number <= Max)
        {
            canonical = number.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        error = RangeMessage;
        return false;
    }

    private static string Format(decimal value) => value.ToString("N0", CultureInfo.InvariantCulture);
}

/// <summary>The built-in settings registry. The infrastructure seeder inserts any that are missing at startup.</summary>
public static class SettingDefinitions
{
    public static readonly IReadOnlyList<SettingDefinition> All =
    [
        new(SettingNames.MembersPerDay, "2", SettingKind.Integer, 1, 50,
            "Members needed on each day, for every team. A change applies to the next auto-assign, not to days already saved."),
        new(SettingNames.FairnessMonths, "3", SettingKind.Integer, 0, 12,
            "Earlier months auto-assign looks at to decide who gets an extra day. 0 = look at this month only."),
        new(SettingNames.LeaveLowersShare, "0", SettingKind.Integer, 0, 1,
            "0 = days off are made up later in the month, so totals stay equal. 1 = days off lower a person's share."),
        new(SettingNames.MaxMonthsAhead, "12", SettingKind.Integer, 1, 24,
            "How many months ahead people can be assigned."),
        new(SettingNames.EmptyMonthDays, "7", SettingKind.Integer, 0, 365,
            "Days before a month starts when the bell warns that nobody is assigned in it. 7 = January shows from Dec 25. 0 = only once the month has started."),
        new(SettingNames.ReminderDaysBefore, "1", SettingKind.Integer, 0, 30,
            "Days before its date that a new reminder in My Calendar shows in the bell, unless the person chooses otherwise. 0 = on the day."),
        new(SettingNames.NotificationReadHours, "48", SettingKind.Integer, 1, 720,
            "Hours a notification stays in the bell after it is read."),
        new(SettingNames.AuditPageSize, "25", SettingKind.Integer, 1, 100,
            "Entries per page in the audit log."),
    ];

    private static readonly Dictionary<string, SettingDefinition> ByName =
        All.ToDictionary(d => SystemSetting.Normalize(d.Name));

    /// <summary>Finds a built-in by name, ignoring case.</summary>
    public static SettingDefinition? Find(string name) => ByName.GetValueOrDefault(SystemSetting.Normalize(name));
}
