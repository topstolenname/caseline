using System.Security.Cryptography;
using Caseline.Domain.Auditing;
using Caseline.Web.Encryption;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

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
    private static async Task<string> RawAsync(string sql)
    {
        await using var connection = new SqlConnection(SqlServerFixture.AdminConnectionString);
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
    public async Task Setup_encrypts_what_an_older_database_stored_as_plain_text_once_and_audits_it()
    {
        var reference = NewReference();
        await SqlServerFixture.ExecuteAsAdminAsync(
            $"""
            INSERT INTO dbo.Complaints (ReferenceNumber, SubmittedAtUtc, ComplainantName, ContactEmail, ContactPhone, SubjectType, SubjectName, Narrative, Status)
            VALUES ('{reference}', SYSDATETIMEOFFSET(), N'Zoë Example', NULL, N'555-0100', 'InsuranceCompany',
                    N'Example Mutual (fictional)', N'V1: an older synthetic narrative.', 'Received')
            """);

        await using var db = SqlServerFixture.CreateAdminContext();
        var first = await ExistingData.EncryptAsync(db, TestKey.Cipher, DateTimeOffset.UtcNow);
        var second = await ExistingData.EncryptAsync(db, TestKey.Cipher, DateTimeOffset.UtcNow);

        Assert.That(first, Is.EqualTo(3), "name, phone and narrative; the missing email stays NULL");
        Assert.That(second, Is.Zero, "nothing is left to encrypt");
        foreach (var column in new[] { "ComplainantName", "ContactPhone", "Narrative" })
        {
            Assert.That(await RawAsync($"SELECT {column} FROM dbo.Complaints WHERE ReferenceNumber = '{reference}'"), Does.StartWith("v1:"), column);
        }

        var complaint = await db.Complaints.SingleAsync(c => c.ReferenceNumber == reference);
        Assert.Multiple(() =>
        {
            Assert.That(complaint.ComplainantName, Is.EqualTo("Zoë Example"));
            Assert.That(complaint.ContactEmail, Is.Null);
            Assert.That(complaint.ContactPhone, Is.EqualTo("555-0100"));
            Assert.That(complaint.Narrative, Is.EqualTo("V1: an older synthetic narrative."));
        });
        var audited = await db.AuditRecords.Where(a => a.EventType == ExistingData.EventType).OrderByDescending(a => a.Id).FirstAsync();
        Assert.That(audited.Details, Does.StartWith("Encrypted 3 values"));
    }

    [Test]
    [Category("REQ-36")]
    public async Task Setup_stops_when_the_key_is_not_the_one_the_database_was_encrypted_with()
    {
        await AddComplaintAsync();
        await using var db = SqlServerFixture.CreateAdminContext();
        var records = await db.AuditRecords.CountAsync();

        var ex = Assert.ThrowsAsync<InvalidOperationException>(() =>
            ExistingData.EncryptAsync(db, new FieldCipher(RandomNumberGenerator.GetBytes(32)), DateTimeOffset.UtcNow));

        Assert.That(ex!.Message, Does.Contain("not the key"));
        await using var after = SqlServerFixture.CreateAdminContext();
        Assert.That(await after.AuditRecords.CountAsync(), Is.EqualTo(records));
    }
}
