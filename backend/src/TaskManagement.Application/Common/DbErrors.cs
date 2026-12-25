using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Application.Common;

/// <summary>
/// Classifies failed saves without depending on a database provider: the provider's exception is a <see cref="DbException"/>
/// carrying the standard SQLSTATE code.
/// </summary>
public static class DbErrors
{
    /// <summary>SQLSTATE 23505: a unique index was violated.</summary>
    public const string UniqueViolationSqlState = "23505";

    /// <summary>True when the failure is a unique-index violation (23505), e.g. lost a race against a concurrent insert.</summary>
    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is DbException { SqlState: UniqueViolationSqlState };

    /// <summary>Only a unique-key collision or a concurrency conflict means another save won the race; every other database failure is a real error.</summary>
    public static bool IsLostRace(Exception ex) =>
        ex is DbUpdateConcurrencyException
        || ex is DbUpdateException update && IsUniqueViolation(update);
}
