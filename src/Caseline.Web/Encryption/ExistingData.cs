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

    /// <summary>
    /// A database-level extended property. Its value is a short text encrypted with
    /// the key, so that later runs can check the key whatever else the database
    /// holds. Only the database owner can add or remove it.
    /// </summary>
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
    /// After that, it only checks the key. Returns how many values it encrypted.
    /// Raw SQL is used because Entity Framework refuses to read these columns
    /// until they are encrypted. REVIEW.md lists this exception.
    /// </summary>
    public static async Task<int> EncryptAsync(CaselineDbContext db, FieldCipher cipher, DateTimeOffset now)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await ReadMarkerAsync(db) is { } marker)
        {
            CheckKey(marker, cipher);
            return 0;
        }

        var total = 0;
        foreach (var (table, column, key) in Columns)
        {
            // Table, column and key names are the constants above, never input. Only the keys
            // are read first, then one value at a time, so memory use stays small.
            var where = string.Join(" AND ", key.Select((name, i) => $"[{name}] = @p{i}"));
            var keys = await ReadAsync(db, $"SELECT [{string.Join("], [", key)}] FROM dbo.[{table}] WHERE [{column}] IS NOT NULL");
            foreach (var id in keys)
            {
                var plaintext = (string)(await ReadAsync(db, $"SELECT [{column}] FROM dbo.[{table}] WHERE {where}", id))[0][0];
                await using var update = Command(db, $"UPDATE dbo.[{table}] SET [{column}] = @p{id.Length} WHERE {where}",
                    [.. id, cipher.Encrypt(plaintext, $"{table}.{column}")]);
                await update.ExecuteNonQueryAsync();
            }

            total += keys.Count;
        }

        if (total > 0)
        {
            db.AuditRecords.Add(AuditRecord.Create(
                EventType, AuditOutcome.Success,
                new AuditContext(AuditContext.SystemActor, DatabaseCommands.SetupCommand, Environment.MachineName),
                now, details: $"Encrypted {total} values stored before encryption was added."));
            await db.SaveChangesAsync();
        }

        await using var mark = Command(db, "EXEC sys.sp_addextendedproperty @name = @p0, @value = @p1",
            Marker, cipher.Encrypt("Caseline", Marker));
        await mark.ExecuteNonQueryAsync();

        await transaction.CommitAsync();
        return total;
    }

    /// <summary>For the other commands: stops unless setup has run and the key is the one it used.</summary>
    public static async Task CheckKeyAsync(CaselineDbContext db, FieldCipher cipher)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var marker = await ReadMarkerAsync(db)
            ?? throw new InvalidOperationException($"Run {DatabaseCommands.SetupCommand} first. No data was changed.");
        CheckKey(marker, cipher);
    }

    private static async Task<string?> ReadMarkerAsync(CaselineDbContext db)
    {
        var rows = await ReadAsync(db,
            $"SELECT CAST(value AS nvarchar(200)) FROM sys.extended_properties WHERE class = 0 AND name = '{Marker}'");
        return rows.Count > 0 ? (string)rows[0][0] : null;
    }

    /// <summary>
    /// Stops the command if the key cannot decrypt the marker. That means the key was
    /// changed or lost, and carrying on would store new data under a second key.
    /// </summary>
    private static void CheckKey(string markerValue, FieldCipher cipher)
    {
        try
        {
            cipher.Decrypt(markerValue, Marker);
        }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException(
                $"{FieldCipher.KeySetting} is not the key this database was encrypted with. No data was changed.", ex);
        }
    }

    private static async Task<List<object[]>> ReadAsync(CaselineDbContext db, string sql, params object[] values)
    {
        await using var command = Command(db, sql, values);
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

    /// <summary>A command inside the current transaction. The values become @p0, @p1 and so on.</summary>
    private static SqlCommand Command(CaselineDbContext db, string sql, params object[] values)
    {
        var command = new SqlCommand(sql, (SqlConnection)db.Database.GetDbConnection(),
            (SqlTransaction)db.Database.CurrentTransaction!.GetDbTransaction());
        command.Parameters.AddRange(values.Select((value, i) => new SqlParameter($"@p{i}", value)).ToArray());
        return command;
    }
}
