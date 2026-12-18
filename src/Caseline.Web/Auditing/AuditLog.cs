using Caseline.Domain.Auditing;
using Caseline.Web.Data;

namespace Caseline.Web.Auditing;

/// <summary>
/// Creates audit records with the current user, page and time filled in.
/// </summary>
public class AuditLog(CaselineDbContext db, IAuditContextProvider context, TimeProvider clock)
{
    /// <summary>
    /// Writes an audit record for an event that changes no other data, such as a
    /// sign-in attempt or a refused request. The record is saved straight away.
    /// </summary>
    public async Task WriteAsync(
        string eventType, AuditOutcome outcome,
        string? subjectType = null, string? subjectId = null, string? details = null)
    {
        db.AuditRecords.Add(Create(eventType, outcome, subjectType, subjectId, details));
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Builds an audit record without saving it, for the caller to add next to
    /// the change it describes so that both are saved together (REQ-35).
    /// </summary>
    public AuditRecord Create(
        string eventType, AuditOutcome outcome,
        string? subjectType = null, string? subjectId = null, string? details = null) =>
        AuditRecord.Create(eventType, outcome, context.Current, clock.GetUtcNow(), subjectType, subjectId, details);
}
