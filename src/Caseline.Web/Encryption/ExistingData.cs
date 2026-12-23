using System.Security.Cryptography;
using Caseline.Domain.Auditing;
using Caseline.Web.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Caseline.Web.Encryption;

/// <summary>
/// The part of setup-database that brings a database from before REQ-24 up to
/// date: it encrypts what is still stored as plain text. It runs as the database
/// owner, because the app's own login may not change case notes.
/// <para>
/// It happens once in a database's life, and a marker in the database records
/// that it is done. Without the marker, setup would have to guess which values
/// are plain text, and text that someone later wrote straight into the database
/// would be encrypted by the next setup and look genuine.
/// </para>
/// </summary>
public static class ExistingData
{
    public const string EventType = "Database.FieldsEncrypted";

    /// <summary>A database-level extended property. Only the database owner can add or remove it.</summary>
    private const string Marker = "Caseline.FieldsEncrypted";

    /// <summary>Each encrypted column and its table's key. Audit details are not here: audit records are never updated (REQ-17).</summary>
    private static readonly (string Table, string Column, string[] Key)[] Columns =
    [
        ("Complaints", "ComplainantName", ["Id"]),
        ("Complaints", "ContactEmail", ["Id"]),
        ("Complaints", "ContactPhone", ["Id"]),
        ("Complaints", "Narrative", ["Id"]),
        ("CaseNotes", "Text", ["Id"]),
        ("AspNetUserTokens", "Value", ["UserId", "LoginProvider", "Name"]),
    ];

    /// <summary>
    /// The first time, encrypts every value in <see cref="Columns"/>, writes one
    /// audit record with the count, and sets the marker, all in one transaction.
    /// After that, it only checks the key. Returns how many values it encrypted. Raw SQL is used
    /// because Entity Framework refuses to read these columns until they are
    /// encrypted. REVIEW.md lists this exception.
    /// </summary>
    public static async Task<int> EncryptAsync(CaselineDbContext db, FieldCipher cipher, DateTimeOffset now)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if ((await ReadAsync(db, $"SELECT name FROM sys.extended_properties WHERE class = 0 AND name = '{Marker}'")).Count > 0)
        {
            await CheckKeyAsync(db, cipher);
            return 0;
        }

        var total = 0;
        foreach (var (table, column, key) in Columns)
        {
            // Table, column and key names are the constants above, never input.
            var rows = await ReadAsync(db,
                $"SELECT [{column}], [{string.Join("], [", key)}] FROM dbo.[{table}] WHERE [{column}] IS NOT NULL");
            var where = string.Join(" AND ", key.Select((name, i) => $"[{name}] = @p{i + 1}"));
            foreach (var row in rows)
            {
                row[0] = cipher.Encrypt((string)row[0], $"{table}.{column}");
                await using var update = Command(db, $"UPDATE dbo.[{table}] SET [{column}] = @p0 WHERE {where}");
                update.Parameters.AddRange(row.Select((value, i) => new SqlParameter($"@p{i}", value)).ToArray());
                await update.ExecuteNonQueryAsync();
            }

            total += rows.Count;
        }

        if (total > 0)
        {
            db.AuditRecords.Add(AuditRecord.Create(
                EventType, AuditOutcome.Success,
                new AuditContext(AuditContext.SystemActor, DatabaseCommands.SetupCommand, Environment.MachineName),
                now, details: $"Encrypted {total} values stored before encryption was added."));
            await db.SaveChangesAsync();
        }

        await using var mark = Command(db, "EXEC sys.sp_addextendedproperty @name = @p0, @value = @p1");
        mark.Parameters.AddRange([new SqlParameter("@p0", Marker), new SqlParameter("@p1", now.UtcDateTime.ToString("u"))]);
        await mark.ExecuteNonQueryAsync();

        await transaction.CommitAsync();
        return total;
    }

    /// <summary>
    /// Stops setup if the newest encrypted audit record cannot be decrypted. That
    /// means the key was changed or lost, and carrying on would store new data
    /// under a second key.
    /// </summary>
    private static async Task CheckKeyAsync(CaselineDbContext db, FieldCipher cipher)
    {
        var newest = await ReadAsync(db,
            $"SELECT TOP 1 Details FROM {CaselineDbContext.AuditSchema}.AuditRecords WHERE Details LIKE '{FieldCipher.Prefix}%' ORDER BY Id DESC");
        if (newest.Count == 0)
        {
            return;
        }

        try
        {
            cipher.Decrypt((string)newest[0][0], "AuditRecords.Details");
        }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException(
                $"{FieldCipher.KeySetting} is not the key this database was encrypted with. No data was changed.", ex);
        }
    }

    private static async Task<List<object[]>> ReadAsync(CaselineDbContext db, string sql)
    {
        await using var command = Command(db, sql);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<object[]>();
        while (await reader.ReadAsync())
        {
            var row = new object[reader.FieldCount];
            reader.GetValues(row);
            rows.Add(row);
        }

        return rows;
    }

    /// <summary>A command inside the current transaction.</summary>
    private static SqlCommand Command(CaselineDbContext db, string sql) =>
        new(sql, (SqlConnection)db.Database.GetDbConnection(), (SqlTransaction)db.Database.CurrentTransaction!.GetDbTransaction());
}
