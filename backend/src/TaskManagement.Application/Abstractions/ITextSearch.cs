using System.Linq.Expressions;

namespace TaskManagement.Application.Abstractions;

/// <summary>Case-insensitive "contains" search, translated to the database's own operator.</summary>
public interface ITextSearch
{
    /// <summary>
    /// Keeps the rows where any of <paramref name="fields"/> contains <paramref name="term"/>, ignoring case. The term is
    /// matched literally (wildcard characters in it have no special meaning); a null field never matches.
    /// </summary>
    IQueryable<T> WhereAnyContains<T>(IQueryable<T> query, string term, params Expression<Func<T, string?>>[] fields);
}
