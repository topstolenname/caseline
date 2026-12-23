using System.Data.Common;
using Caseline.Web.Encryption;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Caseline.Tests.Integration;

/// <summary>
/// Fails any query that compares an encrypted column with a value (REQ-24). The
/// same text is encrypted differently every time, so such a query finds nothing,
/// and a test that expects nothing would pass whatever is stored.
/// </summary>
internal sealed class EncryptedQueryGuard : DbCommandInterceptor
{
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        var comparesEncryptedText = command.CommandText.Contains($"'{FieldCipher.Prefix}", StringComparison.Ordinal)
            || command.Parameters.Cast<DbParameter>().Any(p => p.Value is string text && FieldCipher.IsEncrypted(text));

        // Saving also reads back generated ids, but starts with SET, INSERT or MERGE.
        return command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) && comparesEncryptedText
            ? throw new InvalidOperationException("This query compares an encrypted column in SQL and can never match. Load the rows, then compare.")
            : new(result);
    }
}
