using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Data;

/// <summary>
/// Save failures that mean "someone else got there first", not "the database
/// could not write". The change and its audit record are both rolled back, the
/// user is told to look again, and it is not logged as an audit failure.
/// </summary>
public static class SaveConflicts
{
    // SQL Server: 2601 = duplicate key in a unique index, 2627 = unique constraint violation.
    private static readonly int[] UniqueViolations = [2601, 2627];

    public static bool IsConflict(DbUpdateException ex) =>
        ex is DbUpdateConcurrencyException
        || ex.InnerException is SqlException sql && UniqueViolations.Contains(sql.Number);

    /// <summary>
    /// True only if the save broke the named unique index. SQL Server names the
    /// index in the message ("... with unique index 'IX_Cases_ComplaintId' ..."),
    /// so callers can tell one duplicate from another, such as a repeated
    /// reference number.
    /// </summary>
    public static bool IsDuplicateIn(DbUpdateException ex, string indexName) =>
        ex.InnerException is SqlException sql
        && UniqueViolations.Contains(sql.Number)
        && sql.Message.Contains($"'{indexName}'", StringComparison.Ordinal);
}
