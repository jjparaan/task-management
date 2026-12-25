using System.Linq.Expressions;

namespace TaskManagement.Application.Common;

/// <summary>A column to sort a list by (one of the names the list allows) and the direction.</summary>
public sealed record SortOrder(string Column, bool Descending);

/// <summary>Reads the <c>sort</c> and <c>dir</c> parameters of a paged list and applies them.</summary>
public static class Sorting
{
    /// <summary>
    /// The order asked for, or null for the list's own order (no <paramref name="sort"/>). Names are matched ignoring case against
    /// <paramref name="columns"/>; anything else adds an error under <c>sort</c> or <c>dir</c>. The direction is ascending unless <c>desc</c>.
    /// </summary>
    public static SortOrder? Parse(string? sort, string? dir, IReadOnlyList<string> columns, ValidationErrors errors)
    {
        var descending = string.Equals(dir, "desc", StringComparison.OrdinalIgnoreCase);
        if (!descending && !string.IsNullOrEmpty(dir) && !dir.Equals("asc", StringComparison.OrdinalIgnoreCase))
            errors.Add("dir", "Direction must be asc or desc.");
        if (string.IsNullOrEmpty(sort)) return null;

        var column = columns.FirstOrDefault(c => c.Equals(sort, StringComparison.OrdinalIgnoreCase));
        if (column is null)
        {
            errors.Add("sort", $"Sort must be one of: {string.Join(", ", columns)}.");
            return null;
        }
        return new SortOrder(column, descending);
    }

    public static IOrderedQueryable<T> OrderBy<T, TKey>(this IQueryable<T> query, Expression<Func<T, TKey>> key, bool descending) =>
        descending ? query.OrderByDescending(key) : query.OrderBy(key);

    public static IOrderedQueryable<T> ThenBy<T, TKey>(this IOrderedQueryable<T> query, Expression<Func<T, TKey>> key, bool descending) =>
        descending ? query.ThenByDescending(key) : query.ThenBy(key);
}
