namespace Caseline.Domain.Cases;

/// <summary>The statuses a case moves through, from intake to closure.</summary>
public enum CaseStatus
{
    New = 1,
    InTriage = 2,
    Assigned = 3,
    InReview = 4,
    AwaitingResponse = 5,
    PendingClosure = 6,
    Closed = 7,
}
