using TaskManagement.Domain.Settings;

namespace TaskManagement.Application.Tests.Domain;

public class SettingDefinitionTests
{
    private static readonly SettingDefinition Whole = new("whole", "10", SettingKind.Integer, 1, 999, "");
    private static readonly SettingDefinition Money = new("money", "100", SettingKind.Decimal, 1, 1_000_000_000, "");
    private static readonly SettingDefinition Days = new("days", "7,30,90", SettingKind.IntegerList, 1, 3650, "");

    private const string ListMessage = "Enter 1 to 6 whole numbers from 1 to 3,650, separated by commas.";

    [Theory]
    [InlineData("1", "1")]
    [InlineData("999", "999")]
    [InlineData("010", "10")]
    [InlineData("+7", "7")]
    public void A_whole_number_in_range_is_accepted_in_canonical_form(string value, string canonical)
    {
        Assert.True(Whole.TryNormalize(value, out var stored, out var error));
        Assert.Equal(canonical, stored);
        Assert.Null(error);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1000")]
    [InlineData("-5")]
    [InlineData("2.5")]
    [InlineData("1,000")]
    [InlineData("ten")]
    [InlineData("")]
    public void Anything_else_is_rejected_with_the_range_message(string value)
    {
        Assert.False(Whole.TryNormalize(value, out _, out var error));
        Assert.Equal("Enter a whole number from 1 to 999.", error);
    }

    [Theory]
    [InlineData("2500.50", "2500.50")]
    [InlineData("1", "1")]
    [InlineData("1000000000", "1000000000")]
    public void A_decimal_in_range_is_accepted(string value, string canonical)
    {
        Assert.True(Money.TryNormalize(value, out var stored, out _));
        Assert.Equal(canonical, stored);
    }

    [Theory]
    [InlineData("0.99")]
    [InlineData("1000000000.01")]
    [InlineData("1e3")]
    public void A_decimal_out_of_range_or_in_another_notation_is_rejected(string value)
    {
        Assert.False(Money.TryNormalize(value, out _, out var error));
        Assert.Equal("Enter a number from 1 to 1,000,000,000.", error);
    }

    [Fact]
    public void Every_built_in_default_satisfies_its_own_range()
    {
        Assert.All(SettingDefinitions.All, d => Assert.True(d.TryNormalize(d.DefaultValue, out var canonical, out _) && canonical == d.DefaultValue, d.Name));
    }

    [Fact]
    public void Built_ins_are_found_ignoring_case_and_names_are_unique()
    {
        Assert.Same(SettingDefinitions.All[0], SettingDefinitions.Find(SettingDefinitions.All[0].Name.ToUpperInvariant()));
        Assert.Null(SettingDefinitions.Find("not_a_setting"));
        Assert.Equal(SettingDefinitions.All.Count, SettingDefinitions.All.Select(d => SystemSetting.Normalize(d.Name)).Distinct().Count());
    }

    [Theory]
    [InlineData("7,30,90", "7,30,90")]
    [InlineData("90, 7,30,30", "7,30,90")]
    [InlineData(" 14 ", "14")]
    [InlineData("3650,1", "1,3650")]
    [InlineData("007,30", "7,30")]
    [InlineData("1,2,3,4,5,6", "1,2,3,4,5,6")]
    [InlineData("1,1,1,1,1,1,1,2", "1,2")] // the 1-to-6 limit counts distinct numbers
    public void A_list_of_whole_days_is_stored_sorted_without_duplicates_or_spaces(string value, string canonical)
    {
        Assert.True(Days.TryNormalize(value, out var stored, out var error));
        Assert.Equal(canonical, stored);
        Assert.Null(error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("3651")]
    [InlineData("7,,30")]
    [InlineData("7,")]
    [InlineData(",7")]
    [InlineData("7;30")]
    [InlineData("ten")]
    [InlineData("-7")]
    [InlineData("+7")]
    [InlineData("2.5")]
    [InlineData("7,0")]
    [InlineData("1,2,3,4,5,6,7")]
    [InlineData("99999999999")]
    public void Anything_else_is_rejected_with_the_list_message(string value)
    {
        Assert.False(Days.TryNormalize(value, out _, out var error));
        Assert.Equal(ListMessage, error);
        Assert.Equal(ListMessage, Days.RangeMessage);
    }

    [Fact]
    public void ParseList_returns_the_numbers_ascending_or_null()
    {
        Assert.Equal([7, 30, 90], Days.ParseList("90,7, 30"));
        Assert.Null(Days.ParseList("7,x"));
    }

    [Theory]
    [InlineData("scheduler_members_per_day", "2", 1, 50)]
    [InlineData("scheduler_fairness_months", "3", 0, 12)]
    [InlineData("scheduler_leave_lowers_share", "0", 0, 1)]
    [InlineData("scheduler_max_months_ahead", "12", 1, 24)]
    [InlineData("notification_empty_month_days", "7", 0, 365)]
    [InlineData("reminder_default_days_before", "1", 0, 30)]
    [InlineData("notification_read_retention_hours", "48", 1, 720)]
    [InlineData("audit_page_size", "25", 1, 100)]
    public void The_built_in_settings_have_the_documented_defaults_and_ranges(string name, string value, int min, int max)
    {
        var definition = SettingDefinitions.Find(name);

        Assert.NotNull(definition);
        Assert.Equal((value, SettingKind.Integer, (decimal)min, (decimal)max), (definition.DefaultValue, definition.Kind, definition.Min, definition.Max));
        Assert.Equal(8, SettingDefinitions.All.Count);
    }
}
