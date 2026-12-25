using TaskManagement.Application.Common;

namespace TaskManagement.Api.Tests;

public class PagingTests
{
    [Theory]
    [InlineData(int.MaxValue, 100)]
    [InlineData(int.MaxValue, 1)]
    [InlineData(int.MaxValue, 48)]
    [InlineData(2_000_000_000, 100)]
    public void A_huge_page_is_capped_so_the_offset_cannot_overflow(int page, int pageSize)
    {
        var (p, size) = Paging.Normalize(page, pageSize);

        var offset = checked((p - 1) * size);
        Assert.True(offset >= 0);
    }

    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-5, 1000, 1, 100)]
    [InlineData(3, 20, 3, 20)]
    public void Small_and_invalid_values_are_clamped(int page, int pageSize, int expectedPage, int expectedSize) =>
        Assert.Equal((expectedPage, expectedSize), Paging.Normalize(page, pageSize));
}
