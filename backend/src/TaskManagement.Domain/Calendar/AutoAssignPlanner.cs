namespace TaskManagement.Domain.Calendar;

/// <param name="RecentDays">Days assigned in the earlier months auto-assign looks back at; 0 when that is turned off.</param>
/// <param name="RecentSpecialDays">How many of those were weekends or holidays.</param>
public sealed record PlannerMember(
    string UserId, DateOnly JoinedOn, IReadOnlySet<DateOnly> DaysOff, int RecentDays = 0, int RecentSpecialDays = 0);

public sealed record PlannedAssignment(string UserId, DateOnly Date);
public sealed record PersonTotal(string UserId, int Days, int SpecialDays);
public sealed record ShortDay(DateOnly Date, int Assigned, int Needed);

/// <param name="Month">Any day of the month to plan.</param>
/// <param name="Kept">This month's assignments that stay, whoever they belong to.</param>
public sealed record PlannerInput(
    DateOnly Month, DateOnly Today, int MembersPerDay, bool IncludeWeekends, bool IncludeHolidays, bool LeaveLowersShare,
    IReadOnlySet<DateOnly> Holidays, IReadOnlyList<PlannerMember> Members, IReadOnlyList<PlannedAssignment> Kept);

public sealed record AutoAssignPlan(
    IReadOnlyList<PlannedAssignment> Added, IReadOnlyList<ShortDay> ShortDays, IReadOnlyList<PersonTotal> Totals);

/// <summary>
/// Shares a month's days evenly between a team's members. Pure: the same input always gives the same plan. Weekends and
/// holidays ("special" days) are shared out first and on their own count, so nobody collects them all. Only days after today are filled.
/// </summary>
public static class AutoAssignPlanner
{
    public static bool IsSpecial(DateOnly day, IReadOnlySet<DateOnly> holidays) => IsWeekend(day) || holidays.Contains(day);

    public static bool IsWeekend(DateOnly day) => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>A holiday that falls on a weekend needs both switches.</summary>
    public static bool IsIncluded(DateOnly day, PlannerInput input) =>
        (input.IncludeWeekends || !IsWeekend(day)) && (input.IncludeHolidays || !input.Holidays.Contains(day));

    public static AutoAssignPlan Plan(PlannerInput input)
    {
        var first = new DateOnly(input.Month.Year, input.Month.Month, 1);
        var included = Enumerable.Range(0, DateTime.DaysInMonth(first.Year, first.Month))
            .Select(first.AddDays).Where(day => IsIncluded(day, input)).ToList();
        var people = input.Members.Select(member => new Person(member, input, first, included)).ToList();
        var kept = input.Kept.ToLookup(a => a.Date, a => a.UserId);
        var added = new List<PlannedAssignment>();
        var shortDays = new List<ShortDay>();

        var open = included.Where(day => day > input.Today).ToList();
        foreach (var day in open.Where(d => IsSpecial(d, input.Holidays)).Concat(open.Where(d => !IsSpecial(d, input.Holidays))))
        {
            var special = IsSpecial(day, input.Holidays);
            var there = kept[day].ToHashSet();
            var free = people.Where(p => !there.Contains(p.Id) && !p.Member.DaysOff.Contains(day));
            var chosen = Rank(free, day, special).Take(Math.Max(0, input.MembersPerDay - there.Count)).ToList();
            foreach (var person in chosen)
            {
                person.Assign(day, special);
                added.Add(new PlannedAssignment(person.Id, day));
            }
            if (there.Count + chosen.Count < input.MembersPerDay)
                shortDays.Add(new ShortDay(day, there.Count + chosen.Count, input.MembersPerDay));
        }

        return new AutoAssignPlan(
            added.OrderBy(a => a.Date).ThenBy(a => a.UserId, StringComparer.Ordinal).ToList(),
            shortDays.OrderBy(d => d.Date).ToList(),
            people.OrderBy(p => p.Id, StringComparer.Ordinal).Select(p => new PersonTotal(p.Id, p.Days, p.SpecialDays)).ToList());
    }

    private static IEnumerable<Person> Rank(IEnumerable<Person> free, DateOnly day, bool special) =>
        (special
            ? free.OrderBy(p => p.SpecialShare).ThenBy(p => p.Share).ThenBy(p => p.Member.RecentSpecialDays)
            : free.OrderBy(p => p.Share).ThenBy(p => p.Member.RecentDays))
        .ThenByDescending(p => p.GapFrom(day)).ThenBy(p => p.Id, StringComparer.Ordinal);

    private sealed class Person
    {
        private readonly List<DateOnly> _days;
        private readonly int _credit, _specialCredit;
        private readonly double _free = 1, _freeSpecial = 1;

        public Person(PlannerMember member, PlannerInput input, DateOnly first, List<DateOnly> included)
        {
            Member = member;
            _days = input.Kept.Where(a => a.UserId == member.UserId).Select(a => a.Date).ToList();
            SpecialDays = _days.Count(d => IsSpecial(d, input.Holidays));

            // Someone who joined during the month starts level with the team, so they are not given every remaining day.
            if (member.JoinedOn > first)
            {
                var team = input.Members.Where(m => m.JoinedOn <= first).Select(m => m.UserId).ToHashSet();
                var before = input.Kept.Where(a => a.Date < member.JoinedOn && team.Contains(a.UserId)).ToList();
                if (team.Count > 0)
                {
                    _credit = before.Count / team.Count;
                    _specialCredit = before.Count(a => IsSpecial(a.Date, input.Holidays)) / team.Count;
                }
            }

            if (!input.LeaveLowersShare) return;
            var free = included.Where(d => !member.DaysOff.Contains(d)).ToList();
            _free = Math.Max(1, free.Count);
            _freeSpecial = Math.Max(1, free.Count(d => IsSpecial(d, input.Holidays)));
        }

        public PlannerMember Member { get; }
        public string Id => Member.UserId;
        public int Days => _days.Count;
        public int SpecialDays { get; private set; }
        public double Share => (Days + _credit) / _free;
        public double SpecialShare => (SpecialDays + _specialCredit) / _freeSpecial;

        public int GapFrom(DateOnly day) =>
            _days.Count == 0 ? int.MaxValue : _days.Min(d => Math.Abs(d.DayNumber - day.DayNumber));

        public void Assign(DateOnly day, bool special)
        {
            _days.Add(day);
            if (special) SpecialDays++;
        }
    }
}
