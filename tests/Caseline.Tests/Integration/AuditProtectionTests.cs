using Caseline.Domain.Auditing;
using Caseline.Web.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Tests.Integration;

/// <summary>
/// REQ-17: audit records cannot be changed or deleted through the app, and the
/// app's database login has no UPDATE or DELETE permission on the audit table.
/// </summary>
[TestFixture]
public class AuditProtectionTests
{
    private const int SqlPermissionDenied = 229;

    private static async Task<long> AddAuditRecordAsync()
    {
        await using var db = SqlServerFixture.CreateAppContext();
        var record = AuditRecord.Create("Test.Recorded", AuditOutcome.Success, TestData.Context, DateTimeOffset.UtcNow);
        db.AuditRecords.Add(record);
        await db.SaveChangesAsync();
        return record.Id;
    }

    private static async Task<SqlException?> RunAsAppLoginAsync(string sql)
    {
        await using var connection = new SqlConnection(SqlServerFixture.AppConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        try
        {
            await command.ExecuteNonQueryAsync();
            return null;
        }
        catch (SqlException ex)
        {
            return ex;
        }
    }

    [Test]
    [Category("REQ-17")]
    public async Task The_app_login_cannot_update_audit_rows()
    {
        var id = await AddAuditRecordAsync();

        var error = await RunAsAppLoginAsync($"UPDATE audit.AuditRecords SET Details = 'tampered' WHERE Id = {id}");

        Assert.That(error?.Number, Is.EqualTo(SqlPermissionDenied));
    }

    [Test]
    [Category("REQ-17")]
    public async Task The_app_login_cannot_delete_audit_rows()
    {
        var id = await AddAuditRecordAsync();

        var error = await RunAsAppLoginAsync($"DELETE FROM audit.AuditRecords WHERE Id = {id}");

        Assert.That(error?.Number, Is.EqualTo(SqlPermissionDenied));
    }

    [Test]
    [Category("REQ-17")]
    public async Task The_app_login_cannot_truncate_or_alter_the_audit_table()
    {
        var truncate = await RunAsAppLoginAsync("TRUNCATE TABLE audit.AuditRecords");
        var drop = await RunAsAppLoginAsync("DROP TABLE audit.AuditRecords");

        Assert.That(truncate, Is.Not.Null, "TRUNCATE must fail");
        Assert.That(drop, Is.Not.Null, "DROP must fail");
    }

    [Test]
    [Category("REQ-17")]
    public async Task The_app_refuses_to_save_a_changed_audit_record()
    {
        var id = await AddAuditRecordAsync();
        await using var db = SqlServerFixture.CreateAppContext();
        var record = await db.AuditRecords.SingleAsync(a => a.Id == id);

        db.Entry(record).Property(r => r.Details).CurrentValue = "tampered";

        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.That(ex!.Message, Does.Contain("cannot be changed or deleted"));
    }

    [Test]
    [Category("REQ-17")]
    public async Task A_tampering_attempt_through_the_app_is_logged_at_critical_level()
    {
        var id = await AddAuditRecordAsync();
        var logger = new RecordingLogger<CaselineDbContext>();
        await using var db = SqlServerFixture.CreateAppContext(logger);
        var record = await db.AuditRecords.SingleAsync(a => a.Id == id);
        db.Entry(record).Property(r => r.Details).CurrentValue = "tampered";

        Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

        Assert.That(logger.Entries, Has.Some.Matches<(LogLevel Level, string Message)>(
            e => e.Level == LogLevel.Critical && e.Message.Contains("audit record")));
    }

    [Test]
    [Category("REQ-17")]
    public async Task The_app_refuses_to_delete_an_audit_record()
    {
        var id = await AddAuditRecordAsync();
        await using var db = SqlServerFixture.CreateAppContext();
        var record = await db.AuditRecords.SingleAsync(a => a.Id == id);

        db.AuditRecords.Remove(record);

        Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Test]
    [Category("REQ-16")]
    public async Task Stored_timestamps_have_a_zero_UTC_offset()
    {
        var id = await AddAuditRecordAsync();
        await using var db = SqlServerFixture.CreateAppContext();

        var stored = await db.AuditRecords.Where(a => a.Id == id).Select(a => a.OccurredAtUtc).SingleAsync();

        Assert.That(stored.Offset, Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    [Category("REQ-16")]
    public void The_database_rejects_a_non_UTC_audit_timestamp_even_from_the_owner()
    {
        var sql = """
            INSERT INTO audit.AuditRecords (EventType, OccurredAtUtc, Location, Source, Outcome, ActorId)
            VALUES ('Test.NotUtc', '2026-12-17T10:00:00-05:00', '/tests', '192.0.2.1', 'Success', 'test-user')
            """;

        var ex = Assert.ThrowsAsync<SqlException>(() => SqlServerFixture.ExecuteAsAdminAsync(sql));
        Assert.That(ex!.Message, Does.Contain("CK_AuditRecords_OccurredAtUtc_IsUtc"));
    }
}
