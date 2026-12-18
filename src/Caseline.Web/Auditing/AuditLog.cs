using Caseline.Domain.Auditing;
using Caseline.Web.Data;

namespace Caseline.Web.Auditing;

/// <summary>
/// Writes an audit record for an event that changes no other data, such as a
/// sign-in attempt or a refused request. The record is saved straight away.
/// </summary>
public class AuditLog(CaselineDbContext db, IAuditContextProvider context, TimeProvider clock)
{
    public async Task WriteAsync(
        string eventType, AuditOutcome outcome,
        string? subjectType = null, string? subjectId = null, string? details = null)
    {
        db.AuditRecords.Add(AuditRecord.Create(
            eventType, outcome, context.Current, clock.GetUtcNow(), subjectType, subjectId, details));
        await db.SaveChangesAsync();
    }
}
