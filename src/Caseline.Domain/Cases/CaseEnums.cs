namespace Caseline.Domain.Cases;

/// <summary>How intake classifies a case. Generic categories for a fictional bureau.</summary>
public enum CaseCategory
{
    ClaimHandling = 1,
    PolicyTermsOrPremium = 2,
    AgentOrAdjusterConduct = 3,
    PossibleFraud = 4,
    Other = 5,
}

/// <summary>The units a case can be routed to. Invented for the fictional bureau (D-024).</summary>
public enum CaseUnit
{
    ConsumerServices = 1,
    AgentLicensing = 2,
    MarketConduct = 3,
    FraudReferral = 4,
}

/// <summary>The outcome an investigator proposes when asking to close a case.</summary>
public enum CaseDisposition
{
    ResolvedWithComplainant = 1,
    NoViolationFound = 2,
    ReferredForFurtherAction = 3,
    WithdrawnByComplainant = 4,
    OutsideJurisdiction = 5,
}

/// <summary>Kinds of entry in a case's history.</summary>
public enum CaseEventKind
{
    Opened = 1,
    Routed = 2,
    Assigned = 3,
    ReviewStarted = 4,
    ResponseRequested = 5,
    ResponseRecorded = 6,
    NoteAdded = 7,
    ClosureProposed = 8,
    ClosureReturned = 9,
    Closed = 10,
}

/// <summary>A request that breaks a case rule, such as an invalid status change. The message is safe to show to users.</summary>
public sealed class CaseRuleException(string message) : Exception(message);
