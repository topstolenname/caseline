using System.Security.Claims;
using Caseline.Domain.Auditing;
using Caseline.Domain.Cases;
using Caseline.Domain.Complaints;
using Caseline.Web.Auditing;
using Caseline.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Cases;

/// <summary>
/// The one path for changing a case. Every action follows the same steps:
/// <list type="number">
/// <item>Load the case and check, on the server, that this user's role may do this to this case (REQ-09).</item>
/// <item>Ask the case to make the change. The case checks the status rules and
/// separation of duties (REQ-10), and adds a history entry (REQ-26).</item>
/// <item>Save the change and its audit record in one transaction (REQ-35).</item>
/// </list>
/// A refusal at step 1 is audited as Denied. A refusal at step 2 is shown to the user.
/// </summary>
public class CaseWorkflow(CaselineDbContext db, AuditLog audit, TimeProvider clock, ILogger<CaseWorkflow> logger)
{
    /// <summary>Loads a case with its complaint, history and notes, or null if there is none.</summary>
    public Task<Case?> FindAsync(int caseId) =>
        db.Cases
            .Include(c => c.Complaint)
            .Include(c => c.Events)
            .Include(c => c.Notes)
            .AsSplitQuery()
            .SingleOrDefaultAsync(c => c.Id == caseId);

    /// <summary>Intake opens a case for a complaint (REQ-26: "creating").</summary>
    public async Task<WorkflowResult> OpenAsync(ClaimsPrincipal user, int complaintId, CaseCategory category)
    {
        var roles = user.Roles();
        if (!CaseAccess.CanOpenAndRoute(roles))
        {
            await audit.WriteAsync("Case.Open", AuditOutcome.Denied, "Complaint", complaintId.ToString(), "Role may not open cases.");
            return WorkflowResult.Forbidden();
        }

        var complaint = await db.Complaints.SingleOrDefaultAsync(c => c.Id == complaintId);
        if (complaint is null)
        {
            return WorkflowResult.NotFound();
        }

        try
        {
            var now = clock.GetUtcNow();
            var opened = Case.Open(complaint, ReferenceNumbers.NewCaseReference(now), category, user.Id(), now);
            db.Cases.Add(opened);
            db.AuditRecords.Add(DescribeForAudit(opened));
            await db.SaveChangesAsync();
            return WorkflowResult.Done(opened.Id);
        }
        catch (CaseRuleException ex)
        {
            db.ChangeTracker.Clear();
            return WorkflowResult.Refused(ex.Message);
        }
        catch (DbUpdateException ex) when (SaveConflicts.IsConflict(ex))
        {
            // Two people opened a case for the same complaint at once; the database's
            // one-case-per-complaint index refused the second.
            db.ChangeTracker.Clear();
            logger.LogInformation(ex, "Complaint {ComplaintId} already had a case opened.", complaintId);
            return WorkflowResult.Refused("A case has already been opened for this complaint.");
        }
    }

    /// <summary>
    /// Runs one action on an existing case. <paramref name="allowed"/> is the
    /// role check for this action; <paramref name="change"/> asks the case to change.
    /// <paramref name="rowVersion"/> is the version the user was looking at, so a
    /// change based on an out-of-date page is refused, not silently applied.
    /// </summary>
    public async Task<WorkflowResult> ChangeAsync(
        ClaimsPrincipal user, int caseId, byte[]? rowVersion, string action,
        Func<IReadOnlyCollection<string>, string, Case, bool> allowed,
        Action<Case, string, DateTimeOffset> change)
    {
        var target = await FindAsync(caseId);
        if (target is null)
        {
            return WorkflowResult.NotFound();
        }

        var roles = user.Roles();
        var userId = user.Id();
        if (!CaseAccess.CanView(roles, userId, target) || !allowed(roles, userId, target))
        {
            await audit.WriteAsync($"Case.{action}", AuditOutcome.Denied, "Case", target.ReferenceNumber, "Role may not do this to this case.");
            return WorkflowResult.Forbidden();
        }

        if (rowVersion is null || !rowVersion.SequenceEqual(target.RowVersion))
        {
            return WorkflowResult.Refused(WorkflowResult.ConflictMessage);
        }

        try
        {
            change(target, userId, clock.GetUtcNow());
            db.AuditRecords.Add(DescribeForAudit(target));
            await db.SaveChangesAsync();
            return WorkflowResult.Done(target.Id);
        }
        catch (CaseRuleException ex)
        {
            db.ChangeTracker.Clear();
            await audit.WriteAsync($"Case.{action}", AuditOutcome.Failure, "Case", target.ReferenceNumber, ex.Message);
            return WorkflowResult.Refused(ex.Message);
        }
        catch (DbUpdateException ex) when (SaveConflicts.IsConflict(ex))
        {
            db.ChangeTracker.Clear();
            logger.LogInformation(ex, "Case {CaseId} was changed by someone else first.", caseId);
            return WorkflowResult.Refused(WorkflowResult.ConflictMessage);
        }
    }

    /// <summary>
    /// The audit record for the latest history entry. Its details are the history
    /// summary, which never holds complaint narrative or note text (REQ-37).
    /// </summary>
    private AuditRecord DescribeForAudit(Case target)
    {
        var latest = target.LastEvent;
        return audit.Create($"Case.{latest.Kind}", AuditOutcome.Success, "Case", target.ReferenceNumber, latest.Summary);
    }
}

/// <summary>What happened to a requested case action.</summary>
public sealed record WorkflowResult(WorkflowOutcome Outcome, int CaseId = 0, string? Message = null)
{
    public const string ConflictMessage =
        "Someone else changed this case while you were looking at it. Review the latest version and try again.";

    public static WorkflowResult Done(int caseId) => new(WorkflowOutcome.Done, caseId);

    public static WorkflowResult Refused(string message) => new(WorkflowOutcome.Refused, Message: message);

    public static WorkflowResult Forbidden() => new(WorkflowOutcome.Forbidden);

    public static WorkflowResult NotFound() => new(WorkflowOutcome.NotFound);
}

public enum WorkflowOutcome
{
    Done,
    Refused,
    Forbidden,
    NotFound,
}
