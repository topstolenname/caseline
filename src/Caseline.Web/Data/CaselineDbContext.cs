using Caseline.Domain.Auditing;
using Caseline.Domain.Cases;
using Caseline.Web.Accounts;
using Caseline.Web.Auditing;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Caseline.Web.Data;

/// <summary>
/// The app's database, including ASP.NET Core Identity's account tables.
/// Three rules are applied on every save:
/// <list type="number">
/// <item>Audit records are never changed or deleted (REQ-17).</item>
/// <item>Every change to an account (user, role membership, MFA key and so on)
/// gets an audit record written automatically, naming the fields that changed
/// but never their values (REQ-12, REQ-37). Identity saves these changes itself,
/// so this is the one place that sees them all.</item>
/// <item>Any change to other data, such as cases, must be saved together with
/// an audit record that the calling code added.</item>
/// </list>
/// One SaveChanges call is one database transaction, so if an audit record
/// cannot be written, the change is rolled back too (REQ-35).
/// </summary>
public class CaselineDbContext(
    DbContextOptions<CaselineDbContext> options,
    ILogger<CaselineDbContext> logger,
    IAuditContextProvider auditContext,
    TimeProvider timeProvider)
    : IdentityDbContext<ApplicationUser>(options)
{
    public const string AuditSchema = "audit";

    public DbSet<Case> Cases => Set<Case>();

    public DbSet<AuditRecord> AuditRecords => Set<AuditRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationUser>(user =>
        {
            user.Property(u => u.DisplayName).HasMaxLength(ApplicationUser.DisplayNameMaxLength);
            user.Property(u => u.UserType).HasConversion<string>().HasMaxLength(20);
        });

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
        ApplyAuditRules();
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
        ApplyAuditRules();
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

    private void ApplyAuditRules()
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

        // Checked before the automatic account records are added, so that they
        // cannot stand in for the audit record of a case change.
        var dataChanged = changes.Any(e => e.Entity is not AuditRecord && !IsAccountEntity(e.Entity));
        var auditAdded = changes.Any(e => e.Entity is AuditRecord);
        if (dataChanged && !auditAdded)
        {
            throw new InvalidOperationException("Every change must be saved together with its audit record.");
        }

        var now = timeProvider.GetUtcNow();
        var context = auditContext.Current;
        foreach (var entry in changes.Where(e => IsAccountEntity(e.Entity)))
        {
            AuditRecords.Add(DescribeAccountChange(entry, context, now));
        }
    }

    private static bool IsAccountEntity(object entity) => entity
        is ApplicationUser
        or IdentityRole
        or IdentityUserRole<string>
        or IdentityUserClaim<string>
        or IdentityUserLogin<string>
        or IdentityUserToken<string>
        or IdentityRoleClaim<string>;

    /// <summary>
    /// Builds the automatic audit record for one account change (AC-2(4)).
    /// Only field names and non-secret identifiers are recorded: never password
    /// hashes, security stamps or MFA keys.
    /// </summary>
    private static AuditRecord DescribeAccountChange(EntityEntry entry, AuditContext context, DateTimeOffset now)
    {
        var action = entry.State switch
        {
            EntityState.Added => "Created",
            EntityState.Deleted => "Removed",
            _ => "Modified",
        };

        var (kind, userId, details) = entry.Entity switch
        {
            ApplicationUser u => ("User", u.Id, entry.State == EntityState.Modified ? ChangedFields(entry) : null),
            IdentityUserRole<string> r => ("UserRole", r.UserId, $"RoleId={r.RoleId}"),
            IdentityUserToken<string> t => ("UserToken", t.UserId, $"Token={t.LoginProvider}/{t.Name}"),
            IdentityUserClaim<string> c => ("UserClaim", c.UserId, $"ClaimType={c.ClaimType}"),
            IdentityUserLogin<string> l => ("UserLogin", l.UserId, $"Provider={l.LoginProvider}"),
            IdentityRole role => ("Role", null, $"Role={role.Name}"),
            IdentityRoleClaim<string> rc => ("RoleClaim", null, $"RoleId={rc.RoleId}"),
            _ => throw new InvalidOperationException("Not an account entity."),
        };

        return AuditRecord.Create($"Account.{kind}{action}", AuditOutcome.Success, context, now,
            subjectType: userId is null ? null : "User", subjectId: userId, details: details);
    }

    /// <summary>
    /// Names the fields whose value really changed. Identity's UpdateAsync marks
    /// every field as modified, so comparing old and new values is what stops
    /// every update being reported as, for example, a password change.
    /// </summary>
    private static string ChangedFields(EntityEntry entry)
    {
        var names = entry.Properties
            .Where(p => p.IsModified
                && p.Metadata.Name != nameof(IdentityUser.ConcurrencyStamp)
                && !Equals(p.OriginalValue, p.CurrentValue))
            .Select(p => p.Metadata.Name)
            .ToList();
        return names.Count == 0 ? "No field values changed." : "Changed: " + string.Join(", ", names);
    }

    private bool HasPendingAuditRecords() =>
        ChangeTracker.Entries<AuditRecord>().Any(e => e.State == EntityState.Added);

    private void LogAuditFailure(Exception ex) =>
        // AU-5: the action did not happen. Alerting personnel is not implemented; see the matrix.
        logger.LogCritical(ex, "Audit record could not be written. The change was rolled back and did not take effect.");
}
