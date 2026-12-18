namespace Caseline.Domain.Auditing;

/// <summary>The outcome of an audited event (AU-3 item 5).</summary>
public enum AuditOutcome
{
    Success = 1,
    Failure = 2,
    Denied = 3,
}
