using TaskManagement.Application.Common;
using TaskManagement.Application.Rbac;

namespace TaskManagement.Application.Tests.UseCases;

public class RoleNameRulesTests
{
    [Theory]
    [InlineData("Cashier", "Cashier")]
    [InlineData("  Night Pharmacist ", "Night Pharmacist")]
    [InlineData("Part-time 2", "Part-time 2")]
    [InlineData("QA", "QA")]
    [InlineData("Abcdefghijklmnopqrstuvwxyzabcdefghijklmn", "Abcdefghijklmnopqrstuvwxyzabcdefghijklmn")] // exactly 40
    public void A_good_name_is_returned_trimmed(string raw, string expected)
    {
        var errors = new ValidationErrors();

        Assert.Equal(expected, RoleNameRules.Validate(raw, "name", errors));
        Assert.False(errors.Any);
    }

    [Theory]
    [InlineData(null, "Role name is required.")]
    [InlineData("   ", "Role name is required.")]
    [InlineData("A", "Role name must be 2 to 40 characters.")]
    [InlineData("Abcdefghijklmnopqrstuvwxyzabcdefghijklmno", "Role name must be 2 to 40 characters.")] // 41
    [InlineData("Cash_ier", "Role name can contain only letters, digits, spaces and hyphens.")]
    [InlineData("Cashier!", "Role name can contain only letters, digits, spaces and hyphens.")]
    [InlineData("Ünicode", "Role name can contain only letters, digits, spaces and hyphens.")]
    [InlineData("pm", "A role with this name already exists.")]
    [InlineData(" SUPERADMIN ", "A role with this name already exists.")]
    [InlineData("Lead", "A role with this name already exists.")]
    public void A_bad_name_is_reported_on_the_field_and_returns_null(string? raw, string message)
    {
        var errors = new ValidationErrors();

        Assert.Null(RoleNameRules.Validate(raw, "name", errors));
        Assert.Equal([message], errors.ToDictionary()["name"]);
    }
}
