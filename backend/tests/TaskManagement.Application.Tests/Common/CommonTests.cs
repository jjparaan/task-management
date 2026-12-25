using System.Data.Common;
using TaskManagement.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Application.Tests.Common;

public class ResultTests
{
    [Fact]
    public void A_value_converts_to_a_success()
    {
        Result<int> result = 42;

        Assert.Equal(ResultKind.Success, result.Kind);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Validation_errors_convert_to_an_invalid_result_that_has_no_value()
    {
        Result<int> result = new ValidationErrors().Add("name", "Name is required.");

        Assert.Equal(ResultKind.Invalid, result.Kind);
        Assert.Equal(["Name is required."], result.Errors.ToDictionary()["name"]);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Conflict_and_unauthorized_carry_their_message()
    {
        Assert.Equal("try again", Result<int>.Conflict("try again").Message);
        Assert.Equal(ResultKind.Unauthorized, Result<int>.Unauthorized("no").Kind);
        Assert.Throws<InvalidOperationException>(() => Result<int>.NotFound().Errors);
    }
}

public class ValidationErrorsTests
{
    [Fact]
    public void Messages_are_grouped_per_field_in_the_order_the_fields_were_first_reported()
    {
        var errors = new ValidationErrors()
            .Add("sku", "SKU is required.")
            .Add("items[0].id", "Setting not found.")
            .Add("sku", "SKU already exists.");

        Assert.True(errors.Any);
        var dictionary = errors.ToDictionary();
        Assert.Equal(["sku", "items[0].id"], dictionary.Keys);
        Assert.Equal(["SKU is required.", "SKU already exists."], dictionary["sku"]);
    }

    [Fact]
    public void A_new_collection_has_no_errors()
    {
        Assert.False(new ValidationErrors().Any);
        Assert.Empty(new ValidationErrors().ToDictionary());
    }
}

public class PagingTests
{
    [Fact]
    public void A_missing_page_size_falls_back_to_the_default_and_both_are_clamped()
    {
        Assert.Equal((1, 12), Paging.Normalize(1, null, defaultPageSize: 12, max: 48));
        Assert.Equal((1, 48), Paging.Normalize(0, 500, defaultPageSize: 12, max: 48));
        Assert.Equal((int.MaxValue / 48, 48), Paging.Normalize(int.MaxValue, 48, defaultPageSize: 12, max: 48));
    }
}

public class DbErrorsTests
{
    private sealed class FakeDbException(string sqlState) : DbException("boom")
    {
        public override string SqlState { get; } = sqlState;
    }

    [Fact]
    public void Only_a_unique_violation_or_a_concurrency_conflict_is_a_lost_race()
    {
        Assert.True(DbErrors.IsLostRace(new DbUpdateException("x", new FakeDbException("23505"))));
        Assert.True(DbErrors.IsLostRace(new DbUpdateConcurrencyException("x")));
        Assert.False(DbErrors.IsLostRace(new DbUpdateException("x", new FakeDbException("23503"))));
        Assert.False(DbErrors.IsLostRace(new DbUpdateException("x", new InvalidOperationException())));
        Assert.False(DbErrors.IsLostRace(new DbUpdateException("x")));
        Assert.False(DbErrors.IsLostRace(new InvalidOperationException("x")));
    }
}
