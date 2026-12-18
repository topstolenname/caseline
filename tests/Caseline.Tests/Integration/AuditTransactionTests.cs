using Caseline.Domain.Auditing;
using Caseline.Domain.Cases;
using Caseline.Domain.Complaints;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Tests.Integration;

/// <summary>
/// REQ-35: a change and its audit record are saved in one transaction. If the
/// audit record cannot be written, the change does not happen.
/// </summary>
[TestFixture]
[Category("REQ-35")]
public class AuditTransactionTests
{
    [Test]
    public async Task A_change_saved_with_its_audit_record_stores_both()
    {
        var reference = ReferenceNumbers.NewComplaintReference();
        await using (var db = SqlServerFixture.CreateAppContext())
        {
            db.Complaints.Add(TestData.Complaint(reference));
            db.AuditRecords.Add(AuditRecord.Create("Complaint.Submitted", AuditOutcome.Success, TestData.Context,
                DateTimeOffset.UtcNow, "Complaint", reference));
            await db.SaveChangesAsync();
        }

        await using var check = SqlServerFixture.CreateAdminContext();
        Assert.That(await check.Complaints.AnyAsync(c => c.ReferenceNumber == reference), Is.True);
        Assert.That(await check.AuditRecords.AnyAsync(a => a.SubjectId == reference), Is.True);
    }

    [Test]
    public async Task A_change_without_an_audit_record_is_refused_and_nothing_is_saved()
    {
        var reference = ReferenceNumbers.NewComplaintReference();
        await using (var db = SqlServerFixture.CreateAppContext())
        {
            db.Complaints.Add(TestData.Complaint(reference));

            var ex = Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
            Assert.That(ex!.Message, Does.Contain("audit record"));
        }

        await using var check = SqlServerFixture.CreateAdminContext();
        Assert.That(await check.Complaints.AnyAsync(c => c.ReferenceNumber == reference), Is.False);
    }

    [Test]
    public async Task If_the_audit_record_cannot_be_written_the_change_is_rolled_back()
    {
        var reference = ReferenceNumbers.NewComplaintReference();

        // Simulate an audit-logging failure: take away the app's right to insert audit rows.
        await SqlServerFixture.ExecuteAsAdminAsync("DENY INSERT ON SCHEMA::audit TO caseline_app;");
        try
        {
            await using var db = SqlServerFixture.CreateAppContext();
            db.Complaints.Add(TestData.Complaint(reference));
            db.AuditRecords.Add(AuditRecord.Create("Complaint.Submitted", AuditOutcome.Success, TestData.Context,
                DateTimeOffset.UtcNow, "Complaint", reference));

            Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        finally
        {
            await SqlServerFixture.ExecuteAsAdminAsync(
                "REVOKE INSERT ON SCHEMA::audit FROM caseline_app; GRANT INSERT ON SCHEMA::audit TO caseline_app;");
        }

        await using var check = SqlServerFixture.CreateAdminContext();
        Assert.That(await check.Complaints.AnyAsync(c => c.ReferenceNumber == reference), Is.False,
            "the case must not exist, because its audit record was never written");
    }
}
