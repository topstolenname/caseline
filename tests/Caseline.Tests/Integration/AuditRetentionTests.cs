using Caseline.Domain.Auditing;
using Caseline.Web.Configuration;
using Caseline.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Caseline.Tests.Integration;

/// <summary>REQ-38: audit records are kept for at least the configured number of days.</summary>
[TestFixture]
[Category("REQ-38")]
public class AuditRetentionTests
{
    private static readonly SecuritySettings Settings = new()
    {
        LockoutThreshold = 3,
        LockoutMinutes = 120,
        RequireMfa = true,
        IdleTimeoutMinutes = 15,
        AuditRetentionDays = 365,
    };

    [Test]
    public void Pruning_refuses_a_retention_period_below_the_minimum_even_when_called_directly()
    {
        var weak = new SecuritySettings
        {
            LockoutThreshold = 3,
            LockoutMinutes = 120,
            RequireMfa = true,
            IdleTimeoutMinutes = 15,
            AuditRetentionDays = 30,
        };

        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseCommands.PruneAuditAsync(
            SqlServerFixture.AdminConnectionString, weak, DateTimeOffset.UtcNow, NullLoggerFactory.Instance));
        Assert.That(ex!.Message, Does.Contain("below the minimum"));
    }

    [Test]
    public async Task Pruning_removes_only_records_older_than_the_retention_period_and_is_itself_audited()
    {
        var now = new DateTimeOffset(2030, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var marker = Guid.NewGuid().ToString("N")[..12];

        await using (var db = SqlServerFixture.CreateAppContext())
        {
            db.AuditRecords.Add(AuditRecord.Create("Test.Old", AuditOutcome.Success, TestData.Context,
                now.AddDays(-366), "Marker", marker));
            db.AuditRecords.Add(AuditRecord.Create("Test.Kept", AuditOutcome.Success, TestData.Context,
                now.AddDays(-364), "Marker", marker));
            await db.SaveChangesAsync();
        }

        await DatabaseCommands.PruneAuditAsync(SqlServerFixture.AdminConnectionString, Settings, now,
            NullLoggerFactory.Instance);

        await using var check = SqlServerFixture.CreateAdminContext();
        var remaining = await check.AuditRecords.Where(a => a.SubjectId == marker).Select(a => a.EventType).ToListAsync();
        Assert.That(remaining, Is.EquivalentTo(new[] { "Test.Kept" }));
        Assert.That(await check.AuditRecords.AnyAsync(a => a.EventType == "Audit.Pruned" && a.OccurredAtUtc == now), Is.True);
    }
}
