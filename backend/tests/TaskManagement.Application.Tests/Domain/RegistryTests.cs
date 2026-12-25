using TaskManagement.Domain.Auth;

namespace TaskManagement.Application.Tests.Domain;

public class RegistryTests
{
    [Fact]
    public void Only_system_config_and_roles_are_reserved_for_superadmin()
    {
        Assert.Equal([Permissions.SystemConfig, Permissions.Roles], Permissions.All.Where(p => p.SuperAdminOnly).Select(p => p.Key));
        Assert.True(Permissions.IsSuperAdminOnly(Permissions.Roles));
        Assert.False(Permissions.IsSuperAdminOnly(Permissions.Teams));
        Assert.False(Permissions.IsSuperAdminOnly("unknown"));
    }

    [Fact]
    public void Only_users_is_reserved_for_pm_and_superadmin()
    {
        Assert.Equal([Permissions.Users], Permissions.All.Where(p => p.PmOrAbove).Select(p => p.Key));
        Assert.DoesNotContain(Permissions.All, p => p.PmOrAbove && p.SuperAdminOnly);
    }

    [Theory]
    [InlineData("users", "PM", true)]
    [InlineData("users", "Lead", false)]
    [InlineData("users", "Member", false)]
    [InlineData("users", "Head Cashier", false)]
    [InlineData("roles", "PM", false)]
    [InlineData("system_config", "Lead", false)]
    [InlineData("teams", "Lead", true)]
    [InlineData("teams", "Head Cashier", true)]
    [InlineData("holidays", "PM", true)]
    [InlineData("audit", "PM", true)]
    [InlineData("audit", "Lead", true)]
    [InlineData("audit", "Member", true)]
    [InlineData("audit", "Head Cashier", true)]
    [InlineData("unknown", "PM", false)]
    public void A_stored_grant_counts_only_when_the_role_may_hold_the_module(string permission, string role, bool counts)
    {
        Assert.Equal(counts, Permissions.IsGrantable(permission, role));
    }

    [Fact]
    public void Permission_keys_are_unique_and_known()
    {
        Assert.Equal(Permissions.All.Count, Permissions.All.Select(p => p.Key).Distinct().Count());
        Assert.All(Permissions.All, p => Assert.True(Permissions.IsKnown(p.Key)));
        Assert.False(Permissions.IsKnown("Dashboard")); // keys are case-sensitive
    }

    [Fact]
    public void The_four_roles_are_listed_superadmin_first()
    {
        Assert.Equal(["SuperAdmin", "PM", "Lead", "Member"], Roles.BuiltIn);
    }

    [Fact]
    public void The_modules_are_listed_in_menu_order()
    {
        Assert.Equal(
            ["calendar_view", "calendar_manage", "all_teams", "teams", "holidays", "users", "system_config", "roles", "audit"],
            Permissions.All.Select(p => p.Key));
    }

    [Fact]
    public void Audit_is_listed_after_roles_and_is_grantable_to_any_role()
    {
        Assert.Equal("audit", Permissions.Audit);
        Assert.Equal("audit", Permissions.All[^1].Key);
        var audit = Permissions.All.Single(p => p.Key == Permissions.Audit);
        Assert.Equal("Audit log", audit.Label);
        Assert.Equal("Who did what, and when.", audit.Description);
        Assert.False(audit.SuperAdminOnly);
        Assert.False(audit.PmOrAbove);
        Assert.True(Permissions.IsKnown("audit"));
    }
}
