using System.Linq.Expressions;
using System.Reflection;
using TaskManagement.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Infrastructure.Persistence;

public static class Like
{
    /// <summary>Builds a "contains" pattern for PostgreSQL ILIKE, escaping the wildcard characters in <paramref name="term"/>.</summary>
    public static string Contains(string term) =>
        "%" + term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}

/// <summary>
/// <see cref="ITextSearch"/> for PostgreSQL: <c>field ILIKE '%term%'</c> per field, OR-ed together, with the term's wildcard
/// characters escaped and passed as a query parameter.
/// </summary>
public sealed class PostgresTextSearch : ITextSearch
{
    private static readonly MethodInfo ILike = typeof(NpgsqlDbFunctionsExtensions).GetMethod(
        nameof(NpgsqlDbFunctionsExtensions.ILike), [typeof(DbFunctions), typeof(string), typeof(string), typeof(string)])!;

    // The escape character must be passed explicitly: the three-argument overload emits ESCAPE '' which switches escaping off,
    // so an escaped "\_" would then match nothing. It is the backslash Like.Contains puts in front of %, _ and \.
    private static readonly Expression EscapeCharacter = Expression.Constant("\\");

    // EF.Functions, exactly as a hand-written EF.Functions.ILike(...) call would read it.
    private static readonly Expression Functions = Expression.Property(null, typeof(EF), nameof(EF.Functions));

    public IQueryable<T> WhereAnyContains<T>(IQueryable<T> query, string term, params Expression<Func<T, string?>>[] fields)
    {
        if (fields.Length == 0) return query;

        // Reading the pattern from a closure (not a constant) makes EF send it as a parameter, as a captured local would be.
        var holder = new PatternHolder(Like.Contains(term));
        var pattern = Expression.Property(Expression.Constant(holder), nameof(PatternHolder.Pattern));
        var row = Expression.Parameter(typeof(T), "row");

        Expression? any = null;
        foreach (var field in fields)
        {
            var value = new ParameterReplacer(field.Parameters[0], row).Visit(field.Body);
            // field != null && EF.Functions.ILike(field, pattern, "\\")
            Expression match = Expression.AndAlso(
                Expression.NotEqual(value, Expression.Constant(null, typeof(string))),
                Expression.Call(ILike, Functions, value, pattern, EscapeCharacter));
            any = any is null ? match : Expression.OrElse(any, match);
        }

        return query.Where(Expression.Lambda<Func<T, bool>>(any!, row));
    }

    private sealed class PatternHolder(string pattern)
    {
        public string Pattern { get; } = pattern;
    }

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
