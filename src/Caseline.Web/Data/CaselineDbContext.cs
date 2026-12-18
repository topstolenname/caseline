using Caseline.Domain.Auditing;
using Caseline.Domain.Cases;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Data;

/// <summary>
/// The app's database. Two rules are enforced on every save:
/// <list type="number">
/// <item>Audit records are never changed or deleted (REQ-17).</item>
/// <item>Any change to other data must be saved together with at least one
/// audit record. One SaveChanges call is one database transaction, so if the
/// audit record cannot be written, the change is rolled back too (REQ-35).</item>
/// </list>
/// </summary>
public class CaselineDbContext(DbContextOptions<CaselineDbContext> options, ILogger<CaselineDbContext> logger)
    : DbContext(options)
{
    public const string AuditSchema = "audit";

    public DbSet<Case> Cases => Set<Case>();

    public DbSet<AuditRecord> AuditRecords => Set<AuditRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditRecord>(audit =>
        {
            // A separate schema lets the database grant the app INSERT and SELECT
            // on audit data only (see DatabaseCommands.SetupAsync).
            audit.ToTable("AuditRecords", AuditSchema, table =>
                table.HasCheckConstraint("CK_AuditRecords_OccurredAtUtc_IsUtc", "DATEPART(TZOFFSET, [OccurredAtUtc]) = 0"));
            audit.HasKey(a => a.Id);
            audit.Property(a => a.EventType).HasMaxLength(AuditRecord.EventTypeMaxLength).IsUnicode(false);
            audit.Property(a => a.Location).HasMaxLength(AuditRecord.LocationMaxLength);
            audit.Property(a => a.Source).HasMaxLength(AuditRecord.SourceMaxLength);
            audit.Property(a => a.ActorId).HasMaxLength(AuditRecord.ActorIdMaxLength);
            audit.Property(a => a.SubjectType).HasMaxLength(AuditRecord.SubjectTypeMaxLength);
            audit.Property(a => a.SubjectId).HasMaxLength(AuditRecord.SubjectIdMaxLength);
            audit.Property(a => a.Details).HasMaxLength(AuditRecord.DetailsMaxLength);
            audit.Property(a => a.Outcome).HasConversion<string>().HasMaxLength(20);
            audit.HasIndex(a => a.OccurredAtUtc);
        });

        modelBuilder.Entity<Case>(c =>
        {
            c.HasKey(x => x.Id);
            c.Property(x => x.ReferenceNumber).HasMaxLength(Case.ReferenceNumberMaxLength).IsUnicode(false);
            c.HasIndex(x => x.ReferenceNumber).IsUnique();
            c.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceAuditRules();
        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        catch (DbUpdateException ex) when (HasPendingAuditRecords())
        {
            LogAuditFailure(ex);
            throw;
        }
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceAuditRules();
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException ex) when (HasPendingAuditRecords())
        {
            LogAuditFailure(ex);
            throw;
        }
    }

    private void EnforceAuditRules()
    {
        ChangeTracker.DetectChanges();
        var changes = ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        if (changes.Any(e => e.Entity is AuditRecord && e.State != EntityState.Added))
        {
            // A tampering attempt through the app. Nobody is alerted (AU-9 item 2); see the matrix.
            logger.LogCritical("Refused an attempt to change or delete an audit record through the app.");
            throw new InvalidOperationException("Audit records cannot be changed or deleted.");
        }

        var dataChanged = changes.Any(e => e.Entity is not AuditRecord);
        var auditAdded = changes.Any(e => e.Entity is AuditRecord);
        if (dataChanged && !auditAdded)
        {
            throw new InvalidOperationException("Every change must be saved together with its audit record.");
        }
    }

    private bool HasPendingAuditRecords() =>
        ChangeTracker.Entries<AuditRecord>().Any(e => e.State == EntityState.Added);

    private void LogAuditFailure(Exception ex) =>
        // AU-5: the action did not happen. Alerting personnel is not implemented; see the matrix.
        logger.LogCritical(ex, "Audit record could not be written. The change was rolled back and did not take effect.");
}
