using System.Security.Cryptography;
using Caseline.Domain.Auditing;
using Caseline.Web.Data;
using Caseline.Web.Encryption;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Caseline.Tests.Integration;

/// <summary>REQ-24: reading encrypted columns, and bringing an older database up to date.</summary>
[TestFixture]
[Category("REQ-24")]
public class EncryptionTests
{
    private static string NewReference() => "CJ-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    private static async Task<string> AddComplaintAsync()
    {
        var reference = NewReference();
        await using var db = SqlServerFixture.CreateAppContext();
        db.Complaints.Add(TestData.Complaint(reference));
        db.AuditRecords.Add(AuditRecord.Create(
            "Test.Complaint", AuditOutcome.Success, TestData.Context, DateTimeOffset.UtcNow, details: "Readable details."));
        await db.SaveChangesAsync();
        return reference;
    }

    /// <summary>One stored value, as the database holds it.</summary>
    private static async Task<string> RawAsync(string sql, string? connectionString = null)
    {
        await using var connection = new SqlConnection(connectionString ?? SqlServerFixture.AdminConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        return (string)(await command.ExecuteScalarAsync())!;
    }

    [Test]
    public async Task A_complaint_changed_in_the_database_is_refused_not_shown()
    {
        var reference = await AddComplaintAsync();
        await using var db = SqlServerFixture.CreateAdminContext();
        await using var transaction = await db.Database.BeginTransactionAsync(); // never committed, so no other test sees this
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.Complaints SET Narrative = N'Rewritten as plain text.' WHERE ReferenceNumber = {reference}");

        Assert.That(() => db.Complaints.SingleAsync(c => c.ReferenceNumber == reference), Throws.InstanceOf<CryptographicException>());
    }

    [Test]
    [Category("REQ-18")]
    public async Task One_altered_audit_record_is_marked_and_the_rest_can_still_be_read()
    {
        await AddComplaintAsync();
        await AddComplaintAsync();
        await using var db = SqlServerFixture.CreateAdminContext();
        await using var transaction = await db.Database.BeginTransactionAsync(); // never committed
        await db.Database.ExecuteSqlRawAsync(
            """
            UPDATE audit.AuditRecords
            SET Details = STUFF(Details, 20, 1, CASE SUBSTRING(Details, 20, 1) COLLATE Latin1_General_BIN2 WHEN 'A' THEN 'B' ELSE 'A' END)
            WHERE Id = (SELECT MAX(Id) FROM audit.AuditRecords WHERE EventType = 'Test.Complaint')
            """);

        var newestFirst = await db.AuditRecords
            .Where(a => a.EventType == "Test.Complaint").OrderByDescending(a => a.Id).Take(2).ToListAsync();

        Assert.That(newestFirst.Select(a => a.Details), Is.EqualTo(new[] { EncryptedColumns.UnreadableDetails, "Readable details." }));
    }

    [Test]
    [Category("REQ-17")]
    public async Task An_audit_record_from_before_encryption_is_readable_and_never_rewritten()
    {
        var marker = Guid.NewGuid().ToString("N")[..12];
        await SqlServerFixture.ExecuteAsAdminAsync(
            $"""
            INSERT INTO audit.AuditRecords (EventType, OccurredAtUtc, Location, Source, Outcome, ActorId, SubjectId, Details)
            VALUES ('Test.Older', '2026-12-01T00:00:00+00:00', '/tests', '192.0.2.1', 'Success', 'test-user', '{marker}', N'Older details.')
            """);

        await using var db = SqlServerFixture.CreateAdminContext();
        await ExistingData.EncryptAsync(db, TestKey.Cipher, DateTimeOffset.UtcNow);

        Assert.That((await db.AuditRecords.SingleAsync(a => a.SubjectId == marker)).Details, Is.EqualTo("Older details."));
        Assert.That(await RawAsync($"SELECT Details FROM audit.AuditRecords WHERE SubjectId = '{marker}'"), Is.EqualTo("Older details."));
    }

    [Test]
    public async Task Setup_encrypts_an_older_database_once_and_never_encrypts_text_planted_later()
    {
        // A database of its own, as the version before encryption left it.
        var admin = new SqlConnectionStringBuilder(SqlServerFixture.AdminConnectionString) { InitialCatalog = "CaselineUpgrade" }.ConnectionString;
        await using (var old = SqlServerFixture.CreateContext(admin))
        {
            await old.GetService<IMigrator>().MigrateAsync("AccountInactivity");
        }

        const string insert = "INSERT INTO dbo.Complaints (ReferenceNumber, SubmittedAtUtc, ComplainantName, ContactPhone, SubjectType, SubjectName, Narrative, Status) VALUES ";
        await SqlServerFixture.ExecuteAsync(admin, insert +
            "('CJ-OLDER001', SYSDATETIMEOFFSET(), N'Zoë Example', N'555-0100', 'InsuranceCompany', N'Example Mutual (fictional)', N'v1: an older synthetic narrative.', 'Received')");

        await SetUpAsync(admin);

        foreach (var column in new[] { "ComplainantName", "ContactPhone", "Narrative" })
        {
            Assert.That(await RawAsync($"SELECT {column} FROM dbo.Complaints", admin), Does.Match("^v1:[A-Za-z0-9+/]+=*$"), column);
        }

        await using var db = SqlServerFixture.CreateContext(admin);
        var complaint = await db.Complaints.SingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(complaint.ComplainantName, Is.EqualTo("Zoë Example"));
            Assert.That(complaint.ContactEmail, Is.Null, "no value stays NULL");
            Assert.That(complaint.ContactPhone, Is.EqualTo("555-0100"));
            Assert.That(complaint.Narrative, Is.EqualTo("v1: an older synthetic narrative."));
        });

        // Text written straight into the database afterwards must stay recognisable as not genuine.
        await SqlServerFixture.ExecuteAsync(admin, insert +
            "('CJ-PLANTED1', SYSDATETIMEOFFSET(), N'Planted', NULL, 'InsuranceCompany', N'Example Mutual (fictional)', N'Planted text.', 'Received')");
        await SetUpAsync(admin);

        Assert.That(await RawAsync("SELECT Narrative FROM dbo.Complaints WHERE ReferenceNumber = 'CJ-PLANTED1'", admin), Is.EqualTo("Planted text."));
        Assert.That(() => db.Complaints.SingleAsync(c => c.ReferenceNumber == "CJ-PLANTED1"), Throws.InstanceOf<CryptographicException>());
        var audited = await db.AuditRecords.Where(a => a.EventType == ExistingData.EventType).ToListAsync();
        Assert.That(audited.Select(a => a.Details), Is.EqualTo(new[] { "Encrypted 3 values stored before encryption was added." }));
    }

    /// <summary>The real setup command. It is given the app login's own password, so the login does not change.</summary>
    private static Task SetUpAsync(string adminConnectionString) => DatabaseCommands.SetupAsync(
        adminConnectionString, new SqlConnectionStringBuilder(SqlServerFixture.AppConnectionString).Password,
        NullLoggerFactory.Instance, SqlServerFixture.Settings, TestKey.Cipher);

    [Test]
    public async Task The_encryption_migration_refuses_to_be_rolled_back_and_leaves_the_data_readable()
    {
        var reference = await AddComplaintAsync();
        await using var db = SqlServerFixture.CreateAdminContext();

        Assert.That(() => db.GetService<IMigrator>().MigrateAsync("AccountInactivity"),
            Throws.InstanceOf<NotSupportedException>().With.Message.Contains("backup"));
        Assert.That((await db.Complaints.SingleAsync(c => c.ReferenceNumber == reference)).Narrative, Is.Not.Empty);
    }

    [Test]
    [Category("REQ-36")]
    public async Task Setup_stops_when_the_key_is_not_the_one_the_database_was_encrypted_with()
    {
        // A new database holds no encrypted audit record, complaint or note to try the
        // key on, like one whose old audit records have all been pruned.
        var admin = new SqlConnectionStringBuilder(SqlServerFixture.AdminConnectionString) { InitialCatalog = "CaselineOtherKey" }.ConnectionString;
        await using var db = SqlServerFixture.CreateContext(admin);
        await db.Database.MigrateAsync();
        await ExistingData.EncryptAsync(db, TestKey.Cipher, DateTimeOffset.UtcNow);
        Assert.That(await db.AuditRecords.AnyAsync(), Is.False);

        var ex = Assert.ThrowsAsync<InvalidOperationException>(() =>
            ExistingData.EncryptAsync(db, new FieldCipher(RandomNumberGenerator.GetBytes(32)), DateTimeOffset.UtcNow));

        Assert.That(ex!.Message, Does.Contain("not the key"));
        Assert.That(await ExistingData.EncryptAsync(db, TestKey.Cipher, DateTimeOffset.UtcNow), Is.Zero, "the right key still works");
    }

    [TestCase(DatabaseCommands.PruneCommand)]
    [TestCase(DatabaseCommands.DisableInactiveCommand)]
    [Category("REQ-36")]
    public async Task The_other_commands_stop_before_writing_anything_with_a_wrong_key(string command)
    {
        // A database of its own: the commands act on every account and audit record.
        var admin = new SqlConnectionStringBuilder(SqlServerFixture.AdminConnectionString) { InitialCatalog = "CaselineCommands" }.ConnectionString;
        await SetUpAsync(admin);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Admin"] = admin }).Build();
        await using var db = SqlServerFixture.CreateContext(admin);
        var records = await db.AuditRecords.CountAsync();

        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseCommands.RunAsync(
            command, configuration, SqlServerFixture.Settings, new FieldCipher(RandomNumberGenerator.GetBytes(32))));

        Assert.That(ex!.Message, Does.Contain("not the key"));
        Assert.That(await db.AuditRecords.CountAsync(), Is.EqualTo(records));
        Assert.That(await DatabaseCommands.RunAsync(command, configuration, SqlServerFixture.Settings, TestKey.Cipher), Is.Zero, "the right key works");
    }
}
