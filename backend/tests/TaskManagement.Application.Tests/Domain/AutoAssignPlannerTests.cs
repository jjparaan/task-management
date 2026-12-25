using TaskManagement.Domain.Calendar;

namespace TaskManagement.Application.Tests.Domain;

/// <summary>Unless a test says otherwise: January 2027 with New Year's Day listed, 2 people a day, planned on December 25, 2026.</summary>
public class AutoAssignPlannerTests
{
    private static readonly DateOnly January = new(2027, 1, 1);
    private static readonly DateOnly Christmas = new(2026, 12, 25);
    private static readonly HashSet<DateOnly> NewYear = [new(2027, 1, 1)];

    private static DateOnly Jan(int day) => new(2027, 1, day);

    private static PlannerMember Person(int i, IEnumerable<DateOnly>? off = null, DateOnly? joined = null, int recent = 0, int recentSpecial = 0) =>
        new($"u{i:00}", joined ?? new DateOnly(2026, 1, 1), (off ?? []).ToHashSet(), recent, recentSpecial);

    private static List<PlannerMember> People(int count) => Enumerable.Range(1, count).Select(i => Person(i)).ToList();

    private static PlannerInput Input(IReadOnlyList<PlannerMember> members, int need = 2) =>
        new(January, Christmas, need, IncludeWeekends: false, IncludeHolidays: false, LeaveLowersShare: false, NewYear, members, []);

    private static int[] Days(AutoAssignPlan plan) => plan.Totals.Select(t => t.Days).ToArray();

    [Fact]
    public void Totals_and_special_days_never_differ_by_more_than_one()
    {
        var random = new Random(7);
        foreach (var month in Enumerable.Range(0, 6).Select(new DateOnly(2027, 1, 1).AddMonths))
        for (var size = 1; size <= 12; size++)
        for (var need = 1; need <= Math.Min(size, 4); need++)
        foreach (var weekends in new[] { false, true })
        foreach (var holidays in new[] { false, true })
        {
            var listed = Enumerable.Range(0, random.Next(5)).Select(_ => month.AddDays(random.Next(28))).ToHashSet();
            var members = Enumerable.Range(0, size).Select(i => Person(i, recent: random.Next(30), recentSpecial: random.Next(9))).ToList();
            var plan = AutoAssignPlanner.Plan(new PlannerInput(month, Christmas, need, weekends, holidays, false, listed, members, []));

            Assert.InRange(plan.Totals.Max(t => t.Days) - plan.Totals.Min(t => t.Days), 0, 1);
            Assert.InRange(plan.Totals.Max(t => t.SpecialDays) - plan.Totals.Min(t => t.SpecialDays), 0, 1);
            Assert.Empty(plan.ShortDays);
            Assert.Equal(plan.Added.Count, plan.Added.Distinct().Count());
            Assert.All(plan.Added.GroupBy(a => a.Date), day => Assert.Equal(need, day.Count()));
        }
    }

    [Fact]
    public void Days_off_are_made_up_later_so_everyone_still_gets_the_same()
    {
        var off = Enumerable.Range(4, 12).Select(Jan).ToList();
        var members = People(5);
        members[1] = Person(2, off);

        var plan = AutoAssignPlanner.Plan(Input(members));

        Assert.Equal([8, 8, 8, 8, 8], Days(plan));
        Assert.DoesNotContain(plan.Added, a => a.UserId == "u02" && off.Contains(a.Date));
        Assert.Empty(plan.ShortDays);
    }

    [Fact]
    public void With_the_setting_on_days_off_lower_a_persons_share()
    {
        var members = People(5);
        members[1] = Person(2, Enumerable.Range(4, 12).Select(Jan));

        Assert.Equal([9, 5, 9, 9, 8], Days(AutoAssignPlanner.Plan(Input(members) with { LeaveLowersShare = true })));
    }

    [Fact]
    public void Someone_who_joins_mid_month_is_not_loaded_with_the_rest_of_it()
    {
        var before = AutoAssignPlanner.Plan(Input(People(4))).Added.Where(a => a.Date <= Jan(15)).ToList();
        var members = People(4).Append(Person(5, joined: Jan(15))).ToList();

        var plan = AutoAssignPlanner.Plan(Input(members) with { Today = Jan(15), Kept = before });

        Assert.Equal([9, 9, 9, 9, 4], Days(plan));
        Assert.All(plan.Added, a => Assert.True(a.Date > Jan(15)));
    }

    [Fact]
    public void Too_few_people_leaves_days_short_rather_than_booking_someone_twice()
    {
        var plan = AutoAssignPlanner.Plan(Input(People(1)));

        Assert.Equal(20, plan.ShortDays.Count);
        Assert.All(plan.ShortDays, d => Assert.Equal((1, 2), (d.Assigned, d.Needed)));
    }

    [Fact]
    public void Nobody_is_booked_on_a_day_off_even_to_fill_a_gap()
    {
        var plan = AutoAssignPlanner.Plan(Input([Person(1, [Jan(4)]), Person(2, [Jan(4)])]));

        Assert.Equal(new ShortDay(Jan(4), 0, 2), Assert.Single(plan.ShortDays));
        Assert.DoesNotContain(plan.Added, a => a.Date == Jan(4));
    }

    [Fact]
    public void Planning_a_full_month_again_adds_nothing()
    {
        var input = Input(People(5));

        Assert.Empty(AutoAssignPlanner.Plan(input with { Kept = AutoAssignPlanner.Plan(input).Added }).Added);
    }

    [Fact]
    public void Kept_days_count_and_a_day_already_over_the_number_gets_nobody()
    {
        var kept = new[] { 1, 2, 3 }.Select(i => new PlannedAssignment($"u0{i}", Jan(4))).ToList();

        var plan = AutoAssignPlanner.Plan(Input(People(5)) with { Kept = kept });

        Assert.DoesNotContain(plan.Added, a => a.Date == Jan(4));
        Assert.Equal(20 * 2 + 1, plan.Totals.Sum(t => t.Days));
        Assert.InRange(plan.Totals.Max(t => t.Days) - plan.Totals.Min(t => t.Days), 0, 1);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public void A_holiday_on_a_weekend_needs_both_switches(bool weekends, bool holidays, bool included)
    {
        var input = Input(People(3)) with { IncludeWeekends = weekends, IncludeHolidays = holidays, Holidays = new HashSet<DateOnly> { Jan(9) } }; // a Saturday

        Assert.Equal(included, AutoAssignPlanner.IsIncluded(Jan(9), input));
        Assert.Equal(included, AutoAssignPlanner.Plan(input).Added.Any(a => a.Date == Jan(9)));
    }

    [Fact]
    public void An_extra_day_goes_to_whoever_had_the_fewest_in_recent_months()
    {
        // 19 days for 3 people: two get 6 and one gets 7.
        var members = new List<PlannerMember> { Person(1, recent: 21), Person(2, recent: 20), Person(3, recent: 19) };
        var input = Input(members, need: 1) with { Holidays = new HashSet<DateOnly> { Jan(1), Jan(4) } };

        Assert.Equal([6, 6, 7], Days(AutoAssignPlanner.Plan(input)));
    }

    [Fact]
    public void Today_and_earlier_are_never_filled()
    {
        var plan = AutoAssignPlanner.Plan(Input(People(3)) with { Today = Jan(20) });

        Assert.All(plan.Added, a => Assert.True(a.Date > Jan(20)));
        Assert.All(plan.ShortDays, d => Assert.True(d.Date > Jan(20)));
    }

    [Fact]
    public void An_empty_team_gives_an_empty_plan_with_every_day_short()
    {
        var plan = AutoAssignPlanner.Plan(Input([]));

        Assert.Empty(plan.Added);
        Assert.Equal(20, plan.ShortDays.Count);
    }

    [Fact]
    public void The_same_input_always_gives_the_same_plan_whatever_order_the_people_come_in()
    {
        var members = People(7);

        var once = AutoAssignPlanner.Plan(Input(members));
        var again = AutoAssignPlanner.Plan(Input(members.AsEnumerable().Reverse().ToList()));

        Assert.Equal(once.Added, again.Added);
        Assert.Equal(once.Totals, again.Totals);
    }
}
