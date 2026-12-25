namespace TaskManagement.Application.Common;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public static class Paging
{
    /// <summary>Clamps both values; the page is also capped so <c>(page - 1) * pageSize</c> can never overflow an int.</summary>
    public static (int Page, int PageSize) Normalize(int page, int pageSize, int max = 100)
    {
        var size = Math.Clamp(pageSize, 1, max);
        return (Math.Clamp(page, 1, int.MaxValue / size), size);
    }

    /// <summary>As above, but a client that did not ask for a size (<paramref name="pageSize"/> is null) gets <paramref name="defaultPageSize"/>.</summary>
    public static (int Page, int PageSize) Normalize(int page, int? pageSize, int defaultPageSize, int max = 100) =>
        Normalize(page, pageSize ?? defaultPageSize, max);
}
