using Caseline.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Caseline.Tests.Integration.Web;

/// <summary>
/// Simulates the database refusing one kind of audit record: any save that
/// includes a new audit record of <paramref name="eventType"/> fails before
/// anything is sent, as if the audit insert had failed inside the transaction.
/// </summary>
public sealed class FailingAuditInterceptor(string eventType) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        var refused = eventData.Context!.ChangeTracker.Entries<AuditRecord>()
            .Any(e => e.State == EntityState.Added && e.Entity.EventType == eventType);
        if (refused)
        {
            throw new DbUpdateException($"Simulated failure writing the {eventType} audit record.");
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
